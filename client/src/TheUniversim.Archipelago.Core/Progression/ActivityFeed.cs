using TheUniversim.Archipelago.Core.Catalog;
using TheUniversim.Archipelago.Core.Connection;

namespace TheUniversim.Archipelago.Core.Progression;

// All calls run on the Unity thread. Server messages, receipts and confirmations
// can arrive in different orders. Join them by local location, never by item name.
public sealed class ActivityFeed
{
    private readonly Dictionary<long,string> locations;
    private readonly Dictionary<long,CatalogItem> items;
    private readonly Dictionary<long,string> outcomes=new Dictionary<long,string>();
    private readonly Dictionary<long,double> waiting=new Dictionary<long,double>();
    private readonly HashSet<long> checkedIds=new HashSet<long>();
    private readonly List<string> history=new List<string>();
    private readonly Dictionary<long,int> totals=new Dictionary<long,int>();
    private readonly List<string> batch=new List<string>();
    private int count,slot;
    private readonly HashSet<long> starters = new();
    private double flushAt;
    public IReadOnlyList<string> History => history;
    public event Action<string>? Added;

    public ActivityFeed(CatalogDocument catalog)
    {
        locations=catalog.Locations.Where(x=>x.Id.HasValue).ToDictionary(x=>x.Id!.Value,x=>x.ApName);
        items=catalog.Items.Where(x=>x.Id.HasValue).ToDictionary(x=>x.Id!.Value);
    }

    public void Restore(int localSlot,IEnumerable<long> checks,ReceivedItemsSnapshot inventory)
    {
        slot=localSlot;
        checkedIds.Clear();
        checkedIds.UnionWith(checks);
        waiting.Clear();
        outcomes.Clear();
        batch.Clear();
        totals.Clear();
        starters.Clear();
        foreach(var r in inventory.Items)
            if(items.TryGetValue(r.ItemId,out var def) && CapabilitySet.StartingTools(def,r))
                starters.Add(r.ItemId);
        count=inventory.Items.Count;
        foreach(var item in inventory.Items) Increment(item.ItemId);
    }

    private int Increment(long id) => totals[id]=totals.TryGetValue(id,out var n) ? n+1 : 1;
    public static string Plain(string text) => new string(text.Select(c=>char.IsControl(c) ? ' ' :
        c=='<' ? '(' : c=='>' ? ')' : c).ToArray());

    public void Sent(long location,string item,string receiver) =>
        Outcome(location,"Sent "+Plain(item)+" to "+Plain(receiver));

    private void Outcome(long location,string detail)
    {
        if (!locations.ContainsKey(location) || (checkedIds.Contains(location) && !waiting.ContainsKey(location))) return;
        outcomes[location]=detail;
    }

    public void Receive(ReceivedItemsSnapshot snapshot,Func<int,string> player,double now)
    {
        // Full AP resyncs can repeat an earlier prefix of the same inventory.
        while(count<snapshot.Items.Count)
        {
            var r=snapshot.Items[count++];
            int copies=Increment(r.ItemId);
            if(!items.TryGetValue(r.ItemId,out var item)) continue;
            var name=item.ApName;
            if(CapabilitySet.StartingTools(item,r)) starters.Add(r.ItemId);
            var limit=CapabilitySet.PoolLimit(item,starters.Count);
            if(limit>1) name+=" "+copies+"/"+limit;
            if(r.LocationId==-2) { Add("Starting item "+name,now); continue; }
            if(r.PlayerId==slot && locations.ContainsKey(r.LocationId))
                Outcome(r.LocationId,"Found "+name);
            else
                Add("Received "+name+" from "+Plain(player(r.PlayerId)),now);
        }
    }

    public void Confirm(IEnumerable<long> checks,double now)
    {
        foreach(long id in checks)
            if(locations.ContainsKey(id) && checkedIds.Add(id)) waiting[id]=now+.9;
    }

    private void Add(string text,double now)
    {
        history.Add(text);
        Added?.Invoke(text);
        if(batch.Count==0) flushAt=now+.28;
        batch.Add(text);
    }

    public string? Flush(double now)
    {
        foreach(long id in waiting.Keys.ToArray())
        {
            bool known=outcomes.TryGetValue(id,out var detail);
            if(!known && now<waiting[id]) continue;
            waiting.Remove(id);
            outcomes.Remove(id);
            Add(known ? locations[id]+"  |  "+detail : "Checked "+locations[id],now);
        }
        if(batch.Count==0 || now<flushAt) return null;
        var lines=string.Join("\n",batch.Take(3));
        if(batch.Count>3) lines+="\n+"+(batch.Count-3)+" more in Recent (F10)";
        batch.Clear();
        return lines;
    }
}

