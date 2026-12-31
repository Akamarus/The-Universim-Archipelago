using TheUniversim.Archipelago.Core.Connection;
using TheUniversim.Archipelago.Core.Progression;

namespace TheUniversim.Archipelago.Core.Tests.Progression;

public sealed class SyncTests
{
    private readonly SyncRules rules=new(SyncRules.Load());
    private void Give(params string[] items) => rules.Replace(CapabilitySet.FromInventory(rules.Catalog,
        new InventorySnapshot(items.Select(name=>new ReceivedItem(rules.Catalog.AddressableItemIds[name],1,1)))));
    private void GiveAll() => Give(rules.Catalog.Items.Where(i=>i.Id.HasValue)
        .SelectMany(i=>Enumerable.Repeat(i.ApName,i.PoolCount!.Value)).ToArray());

    [Fact]
    public void NoBranchOrItemLocksOnResearch()
    {
        Assert.Equal(126,rules.Catalog.AddressableLocationIds.Count);
        Assert.Equal(126,rules.Catalog.Items.Sum(i=>i.PoolCount??0));
        Assert.DoesNotContain(rules.Catalog.Items,i=>i.Capability?.StartsWith("branch.")==true);
        var research=rules.Catalog.Locations.Where(l=>l.Category=="research").ToArray();
        Assert.Equal(58,research.Length);
        Assert.All(research,l=>Assert.True(rules.Meets(l)));
        rules.Observe(research.Select(l=>l.GameId!),[],0);
        Assert.Equal(58,rules.Reached.Count);
        Assert.False(rules.Goal);
    }

    [Fact]
    public void BlueprintUnlocksDoNotRequireEnergyQuest()
    {
        Assert.True(rules.BuildingLocked("WindTurbineSmall",false));
        Give("Wind Turbine Blueprint");
        Assert.False(rules.BuildingLocked("WindTurbineSmall",true));
        Assert.True(rules.BuildingLocked("KineticPlantSmall",false));
        Assert.False(rules.BuildingLocked("Other",false));
    }

    [Fact]
    public void ResearchChecksAndRewardsAreIndependent()
    {
        rules.Observe(["Fishing","Water Wheel"],[],0);
        Assert.True(rules.HasCheck("Fishing"));
        Assert.False(rules.HasCheck("Build Fishing Pier"));
        Assert.False(rules.RewardOwned("Fishing",true));
        Assert.True(rules.RewardOwned("Unmanaged",true));
        Give("Fishing Pier Blueprint","Farm Blueprint","Primitive Tools - Gathering and Resources");
        Assert.True(rules.RewardOwned("Fishing",false));
        Assert.True(rules.RewardOwned("Agriculture",false));
        Assert.False(rules.HasCheck("Agriculture"));
        Assert.False(rules.RewardOwned("Water Wheel",true));
        rules.Observe([],["FisherPier"],0);
        Assert.True(rules.HasCheck("Build Fishing Pier"));
    }

    [Fact]
    public void EachTechHasOneDistinctReward()
    {
        foreach(var loc in rules.Catalog.Locations.Where(l=>l.Category=="research"))
        {
            var item=rules.Catalog.Items.Single(i=>i.Capability=="reward."+loc.Id);
            Give(item.ApName);
            Assert.True(rules.RewardOwned(loc.GameId!,false));
            Assert.Single(rules.Catalog.Locations,l=>l.Category=="research" && rules.RewardOwned(l.GameId!,true));
        }
    }

    [Fact]
    public void OnlyActualGenerationWins()
    {
        GiveAll();
        rules.Restore(rules.Catalog.AddressableLocationIds.Values);
        rules.ObserveOutput(0);
        rules.ObserveOutput(-1);
        Assert.False(rules.Goal);
        var fresh=new SyncRules(rules.Catalog);
        fresh.ObserveOutput(1);
        fresh.ObserveOutput(0);
        Assert.True(fresh.Goal);
        Assert.Empty(fresh.Reached);
    }

    [Fact]
    public void ProductionCountsAcceptedOutputAndSurvivesReload()
    {
        var record=new ProductionRecord();
        Assert.False(record.Produce("Warehouse","Planks",100,0));
        Assert.False(record.Produce("WoodRefinery","Planks",4,4));
        Assert.True(record.Produce("WoodRefinery","Planks",7,3));
        record.Replay(rules);
        Assert.True(rules.HasCheck("Produce 1 Plank"));
        Assert.False(rules.HasCheck("Produce 5 Planks"));
        record.Output(10);
        var resumed=new ProductionRecord();
        resumed.Restore(record.Save());
        resumed.Restore(record.Save());
        Assert.Equal(4,resumed.Total("Planks"));
        resumed.Produce("WoodRefinery","Planks",1,0);
        resumed.Replay(rules);
        Assert.True(rules.HasCheck("Produce 5 Planks"));
        Assert.True(rules.Goal);
    }

    [Fact]
    public void NewMilestonesAreDistinct()
    {
        rules.Observe([],[],50);
        Assert.Equal(10,rules.Reached.Count);
        foreach(var k in new[]{"Buildings","Adults","Believers","Trees"})
            rules.ObserveMilestone(k,50);
        Assert.Equal(20,rules.Reached.Count);
        Assert.False(rules.Goal);
    }

    [Fact]
    public void PacingSummaryShowsResolvedRatesAndBoosts()
    {
        var d=new Dictionary<string,object>{{"research_percent",10},{"research_floor",2},{"research_cap",20},
            {"construction",500},{"gathering",300},{"refining",500},{"extraction",300},{"maturation",300},
            {"movement",200},{"decay",25},{"faith",300}};
        Assert.Equal("Legacy",new SyncRates(d).Preset);
        foreach(var (id,name) in new[]{(0,"Standard"),(1,"Sync"),(2,"Custom")})
        {
            d["pacing"]=id.ToString();
            Assert.Equal(name,new SyncRates(d).Preset);
        }
        d["pacing"]=1;
        Give("Construction Boost");
        var rates=new SyncRates(d);
        string label=rates.Describe(rules.Inventory,true);
        Assert.Contains("Sync pacing",label);
        Assert.Contains("500%  →  525%",label);
        Assert.Contains("300%  →  450%",label);
        Assert.Contains("Building wear",label);
        Assert.Contains("Cap 20 s",label);
        d["pacing"]=9;
        Assert.Throws<InvalidDataException>(()=>new SyncRates(d));
    }

    [Fact]
    public void RatesHaveFloorsCapsAndInstantMode()
    {
        var d=new Dictionary<string,object>{{"research_percent",10},{"research_floor",2},{"research_cap",20},
            {"construction",500},{"gathering",300},{"refining",300},{"maturation",300},{"movement",200},{"decay",50},{"faith",300}};
        var rates=new SyncRates(d);
        Assert.Equal(20f,rates.Duration(600,rules.Inventory));
        Assert.Equal(2f,rates.Duration(1,rules.Inventory));
        Assert.Equal(10f,rates.Duration(100,rules.Inventory));
        Assert.Equal(5f,rates.Multiplier("construction",rules.Inventory));
        Give("Construction Boost");
        Assert.Equal(5.25f,rates.Multiplier("construction",rules.Inventory));
        d["research_percent"]=0;
        Assert.Equal(.01f,new SyncRates(d).Duration(300,rules.Inventory));
        Assert.Equal(1f,rates.Multiplier("extraction",rules.Inventory));
        d["refining"]=500;
        d["extraction"]=300;
        var sync=new SyncRates(d);
        Assert.Equal(5f,sync.Multiplier("refining",rules.Inventory));
        Assert.Equal(3f,sync.Multiplier("extraction",rules.Inventory));
        Give("Refining Boost");
        Assert.Equal(5.25f,sync.Multiplier("refining",rules.Inventory));
        Assert.Equal(3f,sync.Multiplier("extraction",rules.Inventory));
        foreach (int bad in new[]{24,1001})
        {
            d["extraction"]=bad;
            Assert.Throws<InvalidDataException>(()=>new SyncRates(d));
        }
        d.Remove("extraction");
        d["movement"]=9999;
        Assert.Throws<InvalidDataException>(()=>new SyncRates(d));
    }
}

