using TheUniversim.Archipelago.Core.Connection;
using TheUniversim.Archipelago.Core.Progression;
using TheUniversim.Archipelago.Plugin.Bootstrap;

namespace TheUniversim.Archipelago.Contract.Tests;

public sealed class TrackerTests
{
    [Fact]
    public void ServerCreditDoesNotProveConstruction()
    {
        var catalog = SyncRules.Load();
        var hospital = catalog.Locations.Single(l => l.ApName == "Build Hospital");
        var standing = new HashSet<string>();
        Assert.Empty(TrackerRequirements.BuildingStatus(hospital, null));
        Assert.Contains("AP only", TrackerRequirements.BuildingStatus(hospital, standing));
        standing.Add(hospital.GameId!);
        Assert.Equal("  /  Built", TrackerRequirements.BuildingStatus(hospital, standing));
        Assert.Empty(TrackerRequirements.BuildingStatus(catalog.Locations.First(l => l.Category == "research"), standing));
        var panel = TrackerRequirements.GoalPanel(new SyncRules(catalog));
        Assert.Contains("unfinished battery site", panel);
        Assert.Contains("Any active power consumer", panel);
        Assert.DoesNotContain("Need Battery and Electricity", panel);
    }

    [Fact]
    public void GoalAndBuildChecksAgreeWithAll1024InventoryCombinations()
    {
        var rules = new SyncRules(SyncRules.Load());
        var catalog = rules.Catalog;
        var toggles = new[] { "Battery and Electricity", "Kinetic Generator Blueprint",
            "Wind Turbine Blueprint", "Gas Power Plant Blueprint", "Gas Mine and Gas",
            "School Blueprint", "Glass Factory and Glass", "Metal Mine and Pump Upgrade",
            "Creator Power - Lightning", "Water Pump Blueprint" };
        var all = catalog.Items.Where(i => i.Id.HasValue)
            .SelectMany(i => Enumerable.Repeat(i.ApName, i.PoolCount!.Value)).ToArray();
        bool Ready(string name) => TrackerRequirements.Missing(rules,
            catalog.Locations.Single(l => l.ApName == name)).Count == 0;
        for (int mask = 0; mask < (1 << toggles.Length); mask++)
        {
            bool Has(int bit) => (mask & (1 << bit)) != 0;
            var excluded = toggles.Where((_, bit) => !Has(bit)).ToHashSet();
            rules.Replace(CapabilitySet.FromInventory(catalog, new InventorySnapshot(
                all.Where(n => !excluded.Contains(n)).Select(n => new ReceivedItem(catalog.AddressableItemIds[n], 1, 1)))));
            bool glass = Has(9) && Has(4) && Has(5) && Has(6) && Has(7);
            bool kinetic = Has(1) && Has(7) && Has(9), wind = Has(2) && Has(7) && Has(9), gas = Has(3) && glass;
            Assert.Equal(Has(0) && (kinetic || wind || gas), Ready("Generate Electricity"));
            Assert.Equal(Has(0) && glass, Ready("Build Battery"));
            Assert.Equal(glass, Ready("Produce 3 Glass"));
            var panel = TrackerRequirements.GoalPanel(rules);
            Assert.Equal(Has(0), panel.Contains("Battery site unlocked"));
            Assert.Equal(Has(0), panel.Contains("No need to finish"));
            Assert.Contains("Any active power consumer", panel);
            Assert.Equal(kinetic, panel.Contains("Kinetic Generator   /   AP ready"));
            Assert.Equal(wind, panel.Contains("Wind Turbine   /   AP ready"));
            Assert.Equal(gas, panel.Contains("Gas Power Plant   /   Items owned"));
            Assert.Equal(!Has(9), panel.Contains("Water Pump Blueprint"));
            Assert.Equal(gas, Ready("Build Gas Power Plant"));
            Assert.Contains("water, gas fuel and an educated worker",panel);
            Assert.Equal(!Has(5), panel.Contains("School Blueprint"));
            Assert.Equal(!Has(4), panel.Contains("Gas Mine and Gas"));
            Assert.Equal(!Has(6), panel.Contains("Glass Factory and Glass"));
            Assert.False(rules.Goal);
        }
    }

    [Fact]
    public void GasStatusReportsActualShortagesAndNextCycle()
    {
        Assert.Equal("Idle / inactive, no water, gas 1/2 for next cycle, assign an educated worker",
            TrackerRequirements.GasStatus(false,false,1,2,false,false));
        Assert.Equal("Running / gas 0/2 for next cycle", TrackerRequirements.GasStatus(true,true,0,2,true,true));
        Assert.Equal("Running / water, fuel and staff OK",TrackerRequirements.GasStatus(true,true,2,2,true,true));
        Assert.Equal("Idle / no water",TrackerRequirements.GasStatus(true,false,3,2,true,false));
        Assert.Equal("Idle / assign an educated worker",TrackerRequirements.GasStatus(true,true,3,2,false,false));
    }

    [Fact]
    public void StartingReceiptSuppliesToolsAndAllowsTheReplacementBoost()
    {
        var catalog=SyncRules.Load();
        var starter=new ReceivedItem(catalog.AddressableItemIds["Primitive Tools - Gathering and Resources"],-2,0);
        var boosts=Enumerable.Range(1,9).Select(i=>new ReceivedItem(catalog.AddressableItemIds["Faith Boost"],i,1));
        var opening=CapabilitySet.FromInventory(catalog,new InventorySnapshot(new[]{starter}));
        var rules=new SyncRules(catalog);
        Assert.False(rules.RewardOwned("Primitive Tools",false));
        rules.Replace(opening);
        Assert.True(rules.RewardOwned("Primitive Tools",false));
        Assert.False(rules.HasCheck("Primitive Tools"));
        Assert.False(rules.RewardOwned("Water Wheel",false));
        Assert.Equal(8,CapabilitySet.FromInventory(catalog,new InventorySnapshot(boosts)).Level("bonus.faith"));
        Assert.Equal(9,CapabilitySet.FromInventory(catalog,new InventorySnapshot(boosts.Append(starter))).Level("bonus.faith"));
    }

    [Theory]
    [InlineData("School Blueprint", "Build School")]
    [InlineData("Gas Mine and Gas", "Build Gas Mine")]
    public void GlassRouteTracksExactlyTheAffectedLocations(string missing, string building)
    {
        var rules = new SyncRules(SyncRules.Load());
        var catalog = rules.Catalog;
        var all = catalog.Items.Where(i => i.Id.HasValue)
            .SelectMany(i => Enumerable.Repeat(i.ApName, i.PoolCount!.Value));
        void Give(IEnumerable<string> names) => rules.Replace(CapabilitySet.FromInventory(catalog,
            new InventorySnapshot(names.Select(n => new ReceivedItem(catalog.AddressableItemIds[n], 1, 1)))));
        Give(all.Where(n => n != missing));
        var affected = new[] { building, "Produce 1 Glass", "Produce 3 Glass", "Build Battery",
            "Build Gas Power Plant", "Build Courier Hut", "Build Lumber Mill", "Build Cattle Farm" }.ToList();
        if (missing == "Gas Mine and Gas") affected.Add("Produce 1 Gas");
        foreach (var loc in catalog.Locations)
        {
            var expected = affected.Contains(loc.ApName) ? new[] { missing } : Array.Empty<string>();
            Assert.Equal(expected, TrackerRequirements.Missing(rules, loc));
        }
        Give(all);
        Assert.All(catalog.Locations, loc => Assert.Empty(TrackerRequirements.Missing(rules, loc)));
        Assert.False(rules.Goal);
        rules.ObserveOutput(1);
        Assert.True(rules.Goal);
    }
}
