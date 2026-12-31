using TheUniversim.Archipelago.Plugin.Connection;
using TheUniversim.Archipelago.Core.Connection;
using TheUniversim.Archipelago.Core.Progression;
using var timeout = new CancellationTokenSource(18000);
var token = timeout.Token;
using var gateway = new ArchipelagoGateway(new Version(0,4,0),Console.WriteLine,Console.WriteLine);
var cat=SyncRules.Load();
var rules=new SyncRules(cat);
var inv=ReceivedItemsSnapshot.Empty;
IReadOnlyCollection<long> checks=Array.Empty<long>();
gateway.InventoryChanged += items=>Volatile.Write(ref inv,items);
gateway.CheckedLocationsChanged += ids=>Volatile.Write(ref checks,ids);
var req=new ConnectionRequest("127.0.0.1",38281,"Player",null,"sync-probe");
var login=await gateway.ConnectAsync(req,token);
var rates=new SyncRates(login.SlotData);
if(login.Inventory.Items.Count!=0 || rates.Duration(600,rules.Inventory)!=20) throw new Exception("Fresh slot or rate failure");
var locs=cat.Locations.Where(l=>l.Id.HasValue).ToArray();
var sent=new HashSet<long>();
for(int wave=1; sent.Count<locs.Length; wave++){
 rules.Replace(CapabilitySet.FromInventory(cat,InventorySnapshot.FromReceivedItems(Volatile.Read(ref inv))));
 var available=locs.Where(rules.Meets).ToList();
 rules.Observe(available.Where(l=>l.Category=="research").Select(l=>l.GameId!),available.Where(l=>l.Category=="building").Select(l=>l.GameId!),available.Where(l=>l.Category=="population").Select(l=>int.Parse(l.GameId!)).DefaultIfEmpty().Max());
 foreach(var loc in available.Where(l=>l.Category=="production" || l.Category=="civilization")){
    var parts=loc.GameId!.Split(':'); rules.ObserveMilestone(parts[0],int.Parse(parts[1]));
 }
 var next=rules.Reached.Except(sent).ToArray();
 if(next.Length==0)throw new Exception("Stalled at "+sent.Count);
 sent.UnionWith(next);
 Console.WriteLine($"Wave {wave}: {next.Length} new, {sent.Count} total, goal {rules.Goal}");
 await gateway.SubmitLocationsAsync(next,token);
 while(Volatile.Read(ref inv).Items.Count<sent.Count || Volatile.Read(ref checks).Count<sent.Count)await Task.Delay(40,token);
}
if(rules.Goal) throw new Exception("Goal triggered by checks alone");
rules.ObserveOutput(1);
if(!rules.Goal || sent.Count!=126) throw new Exception("Missing goal");
await gateway.SetGoalCompletedAsync(token);
await Task.Delay(300);
await gateway.DisconnectAsync(token);
var resume=await gateway.ConnectAsync(req,token);
if(resume.CheckedLocations.Count!=126 || resume.Inventory.Items.Count!=126)throw new Exception("Bad resume");
Console.WriteLine("Reconnected with 126 items and 126 checks");
await gateway.DisconnectAsync(token);
