using System.Collections.Concurrent;
using System.Diagnostics;

namespace TheUniversim.Archipelago.Core.Connection;

public sealed class LocalGateway : IDisposable
{
    private readonly string _path, _seed;
    private readonly BlockingCollection<string> _queue=new();
    private readonly ConcurrentDictionary<int,string> _names=new();
    private readonly ConcurrentDictionary<int,TaskCompletionSource<long>> _pending=new();
    private readonly CancellationTokenSource _stop=new();
    private int _serial;
    private long _epoch;
    private bool _authenticated;
    private volatile bool _disposed;
    private ConnectionPhase _phase=ConnectionPhase.Connecting;
    public LocalGateway(string path,string seed) { _path=path; _seed=seed; }
    public event Action<ConnectionState>? StateChanged;
    public event Action<ReceivedItemsSnapshot>? InventoryChanged;
    public event Action<IReadOnlyCollection<long>>? CheckedLocationsChanged;
    public event Action<long,string,string>? SentToPlayer;
    public string PlayerName(int slot)=>_names.TryGetValue(slot,out var name)?name:"Player "+slot;

    public void Start(ConnectionRequest request)=>_ = Task.Run(()=>Run(request));

    private void Run(ConnectionRequest r)
    {
        string error="AP helper stopped. Check the .NET 8 installation and reconnect.";
        try
        {
            using var child=new Process { StartInfo=new ProcessStartInfo(_path){
                WorkingDirectory=Path.GetDirectoryName(_path),UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardInput=true,RedirectStandardOutput=true
            }};
            if(_stop.IsCancellationRequested || !child.Start()) return;
            using var kill=_stop.Token.Register(()=>{
                try { if(!child.HasExited) child.Kill(); } catch(Exception) { }
            });
            using var deadline=new Timer(_=>_stop.Cancel(),null,20000,Timeout.Infinite);
            error="Connection timed out. Check the server and port.";
            child.StandardInput.WriteLine(Wire.Pack(r.Host,r.Port,r.Slot,r.Password,r.ClientId,r.UseTls,_seed));
            child.StandardInput.Flush();
            var writer=Task.Run(()=>{
                try {
                    foreach(var message in _queue.GetConsumingEnumerable())
                    {
                        child.StandardInput.WriteLine(message);
                        child.StandardInput.Flush();
                    }
                } catch(Exception) { Dispose(); }
            });
            try
            {
                while(child.StandardOutput.ReadLine() is string line)
                {
                    Receive(Wire.Read(line),r);
                    if(_authenticated)
                    {
                        deadline.Change(Timeout.Infinite,Timeout.Infinite);
                        error="Lost the AP helper. Reconnect to resume.";
                    }
                    if(_phase==ConnectionPhase.AuthenticationFailed) break;
                }
            }
            finally
            {
                _queue.CompleteAdding();
                if(!child.HasExited) child.Kill();
                writer.Wait(500);
            }
        }
        catch(Exception ex) { error="AP helper unavailable ("+ex.GetType().Name+"). Check installation."; }
        finally
        {
            _queue.CompleteAdding();
            foreach(var p in _pending.Values) p.TrySetCanceled();
            if(!_disposed && _phase!=ConnectionPhase.AuthenticationFailed)
                StateChanged?.Invoke(new ConnectionState(ConnectionPhase.Disconnected,_epoch,r,null,null,error));
        }
    }
    private ReceivedItemsSnapshot Items(string data)=>new(Wire.Rows(data).Select(row=>{
        var a=Wire.Read(row);
        int player=int.Parse(a[2]);
        _names[player]=a[3];
        return new ReceivedItem(long.Parse(a[0]),long.Parse(a[1]),player);
    }));
    private void Receive(string[] a,ConnectionRequest r)
    {
        switch(a[0])
        {
            case "login":
                _authenticated=true;
                _epoch=long.Parse(a[1]);
                _phase=ConnectionPhase.Authenticated;
                var id=new ServerSlotIdentity(a[2],int.Parse(a[3]),int.Parse(a[4]));
                var data=Wire.Rows(a[7]).Select(Wire.Read).ToDictionary(x=>x[0],x=>(object)int.Parse(x[1]));
                var login=new LoginSnapshot(Wire.Ids(a[5]),Items(a[6]),data,id);
                StateChanged?.Invoke(new ConnectionState(_phase,_epoch,r,login,null,null));
                break;
            case "state":
                _phase=(ConnectionPhase)Enum.Parse(typeof(ConnectionPhase),a[1]);
                _epoch=long.Parse(a[2]);
                StateChanged?.Invoke(new ConnectionState(_phase,_epoch,r,null,null,a[3]));
                break;
            case "initialFailure":
                if(_phase==ConnectionPhase.Connecting)
                {
                    _phase=ConnectionPhase.AuthenticationFailed;
                    StateChanged?.Invoke(new ConnectionState(_phase,_epoch,r,null,null,"Server unavailable"));
                }
                break;
            case "items": InventoryChanged?.Invoke(Items(a[1])); break;
            case "checked": CheckedLocationsChanged?.Invoke(Wire.Ids(a[1])); break;
            case "sent": SentToPlayer?.Invoke(long.Parse(a[1]),a[2],a[3]); break;
            case "energy": case "ok": case "failed":
                if(_pending.TryRemove(int.Parse(a[1]),out var p))
                {
                    if(a[0]=="energy") p.TrySetResult(long.Parse(a[2]));
                    else if(a[0]=="ok") p.TrySetResult(0);
                    else p.TrySetException(new IOException("AP send failed"));
                }
                break;
        }
    }
    public Task<long> ExchangeEnergyAsync(long epoch,long joules,CancellationToken token)=>Send("energy",joules.ToString(),token,epoch);
    private async Task<long> Send(string cmd,string data,CancellationToken token,long epoch=0)
    {
        var id=Interlocked.Increment(ref _serial);
        var p=new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id]=p;
        try
        {
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(15000);
            using var cancel=timeout.Token.Register(()=>p.TrySetCanceled());
            _queue.Add(cmd=="energy"?Wire.Pack(cmd,data,id,epoch):Wire.Pack(cmd,data,id),token);
            return await p.Task.ConfigureAwait(false);
        }
        finally { _pending.TryRemove(id,out _); }
    }
    public Task SubmitLocationsAsync(long[] ids,CancellationToken token)=>Send("checks",string.Join(",",ids),token);
    public Task SetGoalCompletedAsync(CancellationToken token)=>Send("goal","",token);
    public void Dispose()
    {
        _disposed=true;
        _queue.CompleteAdding();
        _ = Task.Run(()=>_stop.Cancel());
    }
}
