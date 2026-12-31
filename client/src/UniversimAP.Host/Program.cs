using TheUniversim.Archipelago.Core.Connection;
using TheUniversim.Archipelago.Plugin.Connection;
using System.Text;

Console.OutputEncoding = new UTF8Encoding(false);
Console.InputEncoding = new UTF8Encoding(false);
void Emit(params object[] fields) => Console.WriteLine(Wire.Pack(fields));
if(Console.ReadLine() is not string first) return;
var a=Wire.Read(first);
var request=new ConnectionRequest(a[0],int.Parse(a[1]),a[2],a[3],a[4],bool.Parse(a[5]));
var gateway=new ArchipelagoGateway(new Version(SlotDataCompatibility.ClientVersion)){ExpectedSeed=a[6]==""?null:a[6]};
var controller=new ReconnectController(gateway);
string Items(ReceivedItemsSnapshot snapshot)=>string.Join(",",snapshot.Items.Select(i=>
    Wire.Pack(i.ItemId,i.LocationId,i.PlayerId,gateway.PlayerName(i.PlayerId))));
gateway.InventoryChanged+=items=>Emit("items",Items(items));
gateway.CheckedLocationsChanged+=ids=>Emit("checked",string.Join(",",ids));
gateway.SentToPlayer+=(id,item,name)=>Emit("sent",id,item,name);
gateway.StateChanged+=s=>{
    if(s.Login is not {} login || s.Phase!=ConnectionPhase.Authenticated)
    {
        Emit("state",s.Phase,s.SessionEpoch,s.Error??"");
        return;
    }
    var id=login.ServerIdentity;
    gateway.ExpectedSeed??=id.SeedName;
    var rates=login.SlotData.Where(p=>int.TryParse(p.Value?.ToString(),out _)).Select(p=>Wire.Pack(p.Key,p.Value));
    Emit("login",s.SessionEpoch,id.SeedName,id.Team,id.Slot,string.Join(",",login.CheckedLocations),
        Items(login.Inventory),string.Join(",",rates));
};
// EOF from the parent must end this process even if the socket never returns.
_ = Task.Run(async ()=>{
    try { await controller.ConnectAsync(request,CancellationToken.None); }
    catch(Exception) { Emit("initialFailure"); }
});
async Task Exchange(string[] message)
{
    try
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        long delta = await gateway.ExchangeEnergyAsync(long.Parse(message[3]),long.Parse(message[1]),timeout.Token);
        Emit("energy",message[2],delta);
    }
    catch(Exception) { Emit("failed",message[2]); }
}
while(Console.ReadLine() is string line)
{
    var msg=Wire.Read(line);
    if(msg[0]=="quit") break;
    if(msg[0]=="energy")
    {
        _ = Exchange(msg);
        continue;
    }
    try
    {
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(10));
        if(msg[0]=="checks") await gateway.SubmitLocationsAsync(Wire.Ids(msg[1]),deadline.Token);
        else if(msg[0]=="goal") await gateway.SetGoalCompletedAsync(deadline.Token);
        Emit("ok",msg[2]);
    }
    catch(Exception) { Emit("failed",msg[2]); }
}
