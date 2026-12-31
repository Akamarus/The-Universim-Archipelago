using TheUniversim.Archipelago.Core.Connection;
using TheUniversim.Archipelago.Core.Progression;
using TheUniversim.Archipelago.Plugin.Bootstrap;

namespace TheUniversim.Archipelago.Contract.Tests;

public sealed class LaunchTests
{
    private static SyncRules New(string seed="a",int team=1,int slot=1)
    {
        var r=new SyncRules(SyncRules.Load(true));
        r.BindSlot(seed,team,slot);
        return r;
    }

    [Fact]
    public void OnlyHomeTakeoffWinsAndReplaysWithinSlot()
    {
        var r=New();
        r.ObserveOutput(90);
        r.Observe(new[]{"Aero Space"},new[]{"Cosmodrome"},120);
        Assert.False(r.ObserveLaunch(false,false,true));
        Assert.False(r.ObserveLaunch(true,true,true));
        Assert.False(r.ObserveLaunch(false,true,false));
        Assert.False(r.Goal);
        Assert.True(r.ObserveLaunch(false,true,true));
        Assert.True(r.Goal);
        var record=new ProductionRecord();
        record.RecordFlight(r.FlightKey!);
        var loaded=new ProductionRecord();
        loaded.Restore(record.Save());
        var same=New();
        loaded.Replay(same);
        Assert.True(same.Goal);
        foreach(var other in new[]{New("b"),New("a",2),New("a",1,2),new SyncRules(SyncRules.Load())})
        {
            loaded.Replay(other);
            Assert.False(other.Goal);
        }
        var shortRun=new SyncRules(SyncRules.Load());
        shortRun.BindSlot("a",1,1);
        Assert.False(shortRun.ObserveLaunch(false,true,true));
        shortRun.ObserveOutput(1);
        Assert.True(shortRun.Goal);
    }

    [Fact]
    public void RecoveryModeIsOptInAndLimitedToRocketSupplyBuildings()
    {
        var r=New();
        var shortGoal=new SyncRules(SyncRules.Load());
        shortGoal.ToggleSupplyMode();
        Assert.False(shortGoal.BasicSupplyMode);
        Assert.Equal(1,r.SupplyLevel("GlassFactory",1));
        r.ToggleSupplyMode();
        foreach (string key in new[]{"GlassFactory","OilTower","CementFactory","WoodRefinery","University","Pump"})
            Assert.Equal(0,r.SupplyLevel(key,1));
        Assert.Equal(1,r.SupplyLevel("House",2));
        Assert.Equal(0,r.SupplyLevel("House",0));
        Assert.Equal(1,r.SupplyLevel("Cosmodrome",1));
        Assert.Equal(-1,r.SupplyLevel("Pump",-1));
        r.ToggleSupplyMode();
        Assert.Equal(1,r.SupplyLevel("GlassFactory",1));
    }

    [Theory]
    [InlineData("Cement Mixing", "Cement Factory and Cement")]
    [InlineData("Commercialized Steelmaking", "Steel Factory and Steel")]
    [InlineData("Electronics", "Electronics Factory and Electronics")]
    [InlineData("Modern Chemistry", "Chemical Factory and Chemicals")]
    [InlineData("Oil Refinement", "Fuel Factory and Fuel")]
    [InlineData("Plastic Factory", "Plastic Factory and Plastic")]
    [InlineData("Active Optics", "Observatory Blueprint")]
    [InlineData("Aero Space", "Cosmodrome Blueprint")]
    public void SingleBlueprintUnlocksBeforeItsOwnResearch(string tech, string item)
    {
        var rules=New();
        Assert.False(rules.RewardOwned(tech,true));
        var receipt=new ReceivedItem(rules.Catalog.AddressableItemIds[item],1,1);
        rules.Replace(CapabilitySet.FromInventory(rules.Catalog,new InventorySnapshot(new[]{receipt})));
        Assert.True(rules.RewardOwned(tech,false));
        Assert.Empty(rules.Reached);
        Assert.False(rules.RewardOwned("Water Wheel",true));
        Assert.Contains("Blueprints unlock on receipt",TrackerRequirements.GoalPanel(rules));
    }

    [Fact]
    public void IndustrialStagesUseActualProduction()
    {
        var r=New();
        r.Restore(r.Catalog.AddressableLocationIds.Values);
        Assert.Contains("Generate power",TrackerRequirements.GoalPanel(r));
        Assert.NotEmpty(r.StageRequirement("Tudor Architecture"));
        r.ObserveOutput(1);
        Assert.Empty(r.StageRequirement("Tudor Architecture"));
        Assert.Equal("Produce cement",r.StageRequirement("Industrialisation"));
        var production=new ProductionRecord();
        Assert.False(production.Produce("Warehouse","Cement",1,0));
        Assert.False(production.Produce("CementFactory","Cement",1,1));
        Assert.True(production.Produce("CementFactory","Cement",2,1));
        production.Replay(r);
        Assert.Empty(r.StageRequirement("Industrialisation"));
        Assert.Equal("Produce plastic",r.StageRequirement("Aero Space"));
        Assert.True(production.Produce("PlasticFactory","Plastic",2,0));
        production.Replay(r);
        Assert.Empty(r.StageRequirement("Aero Space"));
        Assert.False(r.Goal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StartingLightningIsDefenceOnly(bool rocket)
    {
        var r=new SyncRules(SyncRules.Load(rocket));
        var names=new[]{"Primitive Tools - Gathering and Resources","Water Pump Blueprint","Well Blueprint","Creator Power - Lightning"};
        var starters=names.Select(n=>new ReceivedItem(r.Catalog.AddressableItemIds[n],-2,0));
        var faith=r.Catalog.Items.Single(i=>i.ApName=="Faith Boost");
        var boosts=Enumerable.Repeat(new ReceivedItem(faith.Id!.Value,1,1),faith.PoolCount!.Value+5);
        r.Replace(CapabilitySet.FromInventory(r.Catalog,new InventorySnapshot(starters.Concat(boosts))));
        Assert.True(r.Inventory.Contains("power.LightingStrike"));
        Assert.Equal(faith.PoolCount!.Value+4,r.Inventory.Level("bonus.faith"));
        Assert.Empty(r.Reached);
        Assert.False(r.Powered);
        Assert.False(r.Goal);
    }

    [Fact]
    public void WaterAndOptionalChecks()
    {
        var r=New();
        var names=new[]{"Primitive Tools - Gathering and Resources","Water Pump Blueprint","Well Blueprint"};
        r.Replace(CapabilitySet.FromInventory(r.Catalog,new InventorySnapshot(
            names.Select(n=>new ReceivedItem(r.Catalog.AddressableItemIds[n],-2,0)))));
        foreach(var tech in new[]{"Primitive Tools","Water Wheel","Waterflow Study"})
        {
            Assert.True(r.RewardOwned(tech,false));
            Assert.False(r.HasCheck(tech));
        }
        r.ObserveOutput(0);
        Assert.False(r.HasCheck("First Generator Output"));
        var rec=new ProductionRecord();
        rec.Output(2);
        var restored=new ProductionRecord();
        restored.Restore(rec.Save());
        restored.Replay(r);
        Assert.True(r.HasCheck("First Generator Output"));
        Assert.DoesNotContain(r.Catalog.Locations,l=>l.GameId?.StartsWith("Quest")==true);
        Assert.False(r.Goal);
        r.ObserveMilestone("UpgradeWell",2);
        Assert.True(r.HasCheck("Well - Upgrade 2"));
        Assert.False(r.HasCheck("Well - Upgrade 3"));
        r.ObserveMilestone("Electronics",150);
        Assert.True(r.HasCheck("Produce 50 Electronics"));
        r.Observe(Array.Empty<string>(), Array.Empty<string>(),200);
        Assert.True(r.HasCheck("Reach 100 Nuggets"));
    }

    [Fact]
    public void ReceivingResearchRewardsDoesNotCompleteResearchOrAdvanceStages()
    {
        var r=New();
        var techs=r.Catalog.Locations.Where(l=>l.Category=="research").ToArray();
        Assert.Equal(168,techs.Length);
        foreach(var tech in techs)
            Assert.Equal(tech.GameId is "Tudor Architecture" or "Industrialisation",
                r.RewardOwned(tech.GameId!,true));
        r.Replace(CapabilitySet.FromInventory(r.Catalog,new InventorySnapshot(
            r.Catalog.AddressableItemIds.Values.Select(id=>new ReceivedItem(id,1,1)))));
        foreach(var tech in techs)
        {
            Assert.Equal(tech.GameId is not ("Tudor Architecture" or "Industrialisation"),
                r.RewardOwned(tech.GameId!,false));
            Assert.False(r.HasCheck(tech.ApName));
        }
        Assert.False(r.Goal);
        Assert.Equal("Generate electricity",r.StageRequirement("Cement Mixing"));
        r.ObserveOutput(1);
        Assert.Equal("Produce cement",r.StageRequirement("Commercialized Steelmaking"));
        r.ObserveMilestone("Cement",1);
        Assert.Equal("Produce plastic",r.StageRequirement("Aero Space"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EmergencyFaithIsTemporaryAndUsesOnlyObservedPopulation(bool rocket)
    {
        var r=new SyncRules(SyncRules.Load(rocket));
        r.Restore(r.Catalog.AddressableLocationIds.Values);
        void Count(int n) => r.Observe(Array.Empty<string>(), Array.Empty<string>(), n);
        Count(19); Count(5);
        Assert.Equal(1f,r.RecoveryMultiplier);
        Count(200); Count(151);
        Assert.False(r.Recovering);
        Count(150); Count(50); Count(179);
        Assert.Equal(1.5f,r.RecoveryMultiplier);
        Assert.Contains("Recovery +50%",TrackerRequirements.GoalPanel(r));
        Count(180);
        Assert.False(r.Recovering);
        Assert.Contains("Engineers Hut",TrackerRequirements.GoalPanel(r));
        Assert.False(r.Goal);
    }

    [Fact]
    public void RetiredChecksAreAbsent()
    {
        var locs=New().Catalog.Locations;
        Assert.DoesNotContain(locs,l=>l.Id>35273336 || l.GameId is "Park_Small" or "Park_Big");
        Assert.Contains(locs,l=>l.GameId=="Park_Medium");
    }

    [Theory]
    [InlineData("Tudor Architecture")]
    [InlineData("Industrialisation")]
    public void EraEffectsFollowLocalResearch(string name)
    {
        var r=New();
        Assert.True(r.Managed(name));
        Assert.False(r.RandomizedReward(name));
        Assert.DoesNotContain("Technology - "+name,r.Catalog.AddressableItemIds.Keys);
        r.Restore(r.Catalog.AddressableLocationIds.Values);
        Assert.False(r.RewardOwned(name,false));
        Assert.True(r.RewardOwned(name,true));
        Assert.True(r.RandomizedReward("Commercialized Steelmaking"));
        Assert.False(r.RewardOwned("Commercialized Steelmaking",true));
    }

    [Fact]
    public void InvasionPreferenceIsLocalAndDoesNotGrantAPItems()
    {
        var r=New();
        Assert.True(r.WarnBeforeInvasion);
        r.WarnBeforeInvasion=false;
        Assert.True(r.ConfirmResearch("Plastic Factory",1));
        Assert.False(r.InvasionPromptActive(2));
        Assert.Empty(r.Reached);
        Assert.False(r.RewardOwned("Plastic Factory",true));
        r.WarnBeforeInvasion=true;
        Assert.False(r.ConfirmResearch("Plastic Factory",5));
    }

    [Fact]
    public void WarningOnlyConfirmsASecondDeliberateClick()
    {
        var r=New();
        Assert.True(r.ConfirmResearch("Modern Chemistry",0));
        Assert.False(r.ConfirmResearch("Plastic Factory",1));
        Assert.True(r.InvasionPromptActive(1));
        Assert.False(r.ConfirmResearch("Plastic Factory",1.1f));
        Assert.True(r.ConfirmResearch("Plastic Factory",2));
        Assert.False(r.InvasionPromptActive(2));
        Assert.False(r.ConfirmResearch("Plastic Factory",4));
        Assert.False(r.ConfirmResearch("Plastic Factory",20));
        Assert.True(new SyncRules(SyncRules.Load()).ConfirmResearch("Plastic Factory",0));
        var tech=new HashSet<string>{"Modern Chemistry"};
        Assert.True(TrackerRequirements.InvasionRisk(tech));
        tech.Add("Plastic Factory");
        Assert.False(TrackerRequirements.InvasionRisk(tech));
    }

    [Fact]
    public void SteelAdviceUsesTheCurrentPlanetAndInventory()
    {
        var r=New();
        r.Restore(r.Catalog.AddressableLocationIds.Values);
        var tech=new HashSet<string>();
        var stock=new Dictionary<string,int>{{"Cement",10},{"Glass",10},{"Iron",25}};
        var built=new HashSet<string>{"University"};
        r.ObserveOutput(2);
        string Advice()=>TrackerRequirements.NextStep(r,tech,built,stock,
            key=>key=="Steel" || key=="Electronics" ? 0 : 1);
        Assert.Contains("Steel Factory and Steel",Advice());
        Assert.Contains("Research Industrialisation",Advice());
        Assert.Contains("2 Cement",Advice());
        tech.Add("Industrialisation");
        r.Replace(CapabilitySet.FromInventory(r.Catalog,new InventorySnapshot(new[]{
            new ReceivedItem(r.Catalog.AddressableItemIds["Steel Factory and Steel"],1,1)})));
        Assert.DoesNotContain("Industrialisation",Advice());
        Assert.Contains("Build Steel Factory",Advice());
        built.Add("SteelFactory");
        Assert.Contains("1 iron and 2 gas",Advice());
    }

    [Fact]
    public void TrackerAndLateRewards()
    {
        var r=New();
        Assert.Equal(316,r.Catalog.AddressableLocationIds.Count);
        Assert.Contains("Hydro Collider Cargo Blueprint",TrackerRequirements.MissingSupplies(r));
        Assert.Equal("launch_completed",r.Catalog.Locations.Single(l=>l.Category=="event").Detector);
        r.Replace(CapabilitySet.FromInventory(r.Catalog,new InventorySnapshot(
            r.Catalog.AddressableItemIds.Values.Select(id=>new ReceivedItem(id,1,1)))));
        foreach(var loc in r.Catalog.Locations)
            Assert.Empty(TrackerRequirements.Missing(r,loc));
        foreach(var id in new[]{"Couriers","Logging","Domestication","Aero Space","Atmospheric Water Harvester"})
        {
            Assert.True(r.Managed(id));
            Assert.True(r.RewardOwned(id,false));
            Assert.True(r.RewardOwned(id,true));
        }
        Assert.Empty(TrackerRequirements.MissingSupplies(r));
        Assert.Contains("AP supplies unlocked",TrackerRequirements.GoalPanel(r));
        var panel=TrackerRequirements.CargoPanel(new Dictionary<string,int>{{"Steel",42}});
        Assert.Contains("42 / 95",panel);
        Assert.Contains("Hydro Collider",panel);
    }
}
