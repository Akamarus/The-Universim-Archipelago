using TheUniversim.Archipelago.Plugin.Hooks;
using TheUniversim.Archipelago.Core.Connection;
using TheUniversim.Archipelago.Core.Progression;

namespace TheUniversim.Archipelago.Core.Tests.Progression;

public class EnergyChoiceTests
{
    [Theory]
    [InlineData("Aerodynamic Modelling")]
    [InlineData("Motorized Running Wheel")]
    public void BranchUpgradesStayNativeInRocketOnly(string name)
    {
        var r=new SyncRules(SyncRules.Load(true));
        Assert.False(r.Managed(name));
        Assert.True(EnergyChoice.InScope(r,name));
        Assert.False(EnergyChoice.InScope(new SyncRules(SyncRules.Load()),name));
        r.Observe(new[]{name},Array.Empty<string>(),0);
        Assert.Empty(r.Reached);
    }

    [Fact]
    public void ApLimitsResearchButLeavesVanillaAlone()
    {
        var rules = new SyncRules(SyncRules.Load());
        var research = rules.Catalog.Locations.Where(l => l.Category == "research").ToList();
        Assert.Equal(58, research.Count);
        Assert.All(research, l => Assert.True(EnergyChoice.InScope(rules, l.GameId)));
        Assert.True(EnergyChoice.InScope(rules, "Electricity"));
        Assert.True(EnergyChoice.InScope(rules, "Hunting "));
        foreach (var name in new[] { "Tudor Architecture", "Speleology", "Unknown future research", null })
        {
            Assert.False(EnergyChoice.InScope(rules, name));
            Assert.True(EnergyChoice.InScope(null, name));
        }
    }

    [Theory]
    [InlineData("Wind Energy")]
    [InlineData("Kinetic Energy")]
    [InlineData("Combustion Energy")]
    public void ChoiceIsNotACheckAndBlueprintAccessIsIndependent(string chosen)
    {
        var rules = new SyncRules(SyncRules.Load());
        Assert.True(EnergyChoice.InScope(rules, chosen));
        Assert.False(rules.Managed(chosen));
        rules.Observe([chosen], [], 0);
        Assert.Empty(rules.Reached);
        var plants = new[] { ("Wind Energy", "WindTurbineSmall", "Wind Turbine Blueprint"),
            ("Kinetic Energy", "KineticPlantSmall", "Kinetic Generator Blueprint"),
            ("Combustion Energy", "GasPowerPlant", "Gas Power Plant Blueprint") };
        foreach (var (_, _, blueprint) in plants)
        {
            rules.Replace(CapabilitySet.FromInventory(rules.Catalog, new InventorySnapshot(
                [new ReceivedItem(rules.Catalog.AddressableItemIds[blueprint], 1, 1)])));
            foreach (var (energy, building, item) in plants)
                Assert.Equal(item != blueprint, rules.BuildingLocked(building, chosen != energy));
        }
    }

    [Theory]
    [InlineData("Wind Energy")]
    [InlineData("Combustion Energy")]
    [InlineData("Kinetic Energy")]
    public void OnlySkipTheElectricityQuestDuringAp(string name)
    {
        Assert.True(EnergyChoice.SkipQuest(true,name,true));
        Assert.False(EnergyChoice.SkipQuest(false,name,true));
        Assert.False(EnergyChoice.SkipQuest(true,name,false));
    }

    [Fact]
    public void KeepOtherQuestRequirements()
    {
        Assert.False(EnergyChoice.SkipQuest(true,"Speleology",true));
        Assert.False(EnergyChoice.SkipQuest(true,"Electricity",true));
        Assert.False(EnergyChoice.SkipQuest(true,null,true));
    }
}
