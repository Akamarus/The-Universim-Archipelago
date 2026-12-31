using TheUniversim.Archipelago.Core.Catalog;
using TheUniversim.Archipelago.Core.Connection;
using TheUniversim.Archipelago.Core.Progression;
using TheUniversim.Archipelago.Core.Reconciliation;

namespace TheUniversim.Archipelago.Core.Tests.Reconciliation;

public sealed class ReconciliationEngineTests
{
    private readonly CatalogDocument _catalog = CatalogLoader.LoadEmbedded();

    [Fact]
    public void Completed_but_unacknowledged_research_is_planned_once()
    {
        var engine = new ReconciliationEngine(_catalog);
        ProgressSnapshot progress = ProgressSnapshot.FromCompletedResearch(
            _catalog,
            new[] { "Primitive Tools" });

        ReconciliationPlan plan = engine.BuildPlan(
            progress,
            new InventorySnapshot(Array.Empty<ReceivedItem>()),
            Array.Empty<long>(),
            SlotSettings.Prototype);

        Assert.Equal(new[] { 35_273_001L }, plan.MissingServerChecks);
        Assert.False(plan.DesiredCapabilities.Contains("research.recreation"));
        Assert.False(plan.GoalCompleted);
    }

    [Fact]
    public void Authoritative_server_check_suppresses_duplicate_submission()
    {
        var engine = new ReconciliationEngine(_catalog);
        ProgressSnapshot progress = ProgressSnapshot.FromCompletedResearch(
            _catalog,
            new[] { "Primitive Tools" });

        ReconciliationPlan first = engine.BuildPlan(
            progress,
            new InventorySnapshot(Array.Empty<ReceivedItem>()),
            new[] { 35_273_001L },
            SlotSettings.Prototype);
        ReconciliationPlan second = engine.BuildPlan(
            progress,
            new InventorySnapshot(Array.Empty<ReceivedItem>()),
            new[] { 35_273_001L },
            SlotSettings.Prototype);

        Assert.Empty(first.MissingServerChecks);
        Assert.Equal(first, second);
    }

    [Fact]
    public void Full_inventory_replacement_drives_capabilities_and_goal()
    {
        var engine = new ReconciliationEngine(_catalog);
        var inventory = new InventorySnapshot(new[]
        {
            new ReceivedItem(35_272_001L, 35_273_001L, 1),
            new ReceivedItem(35_272_001L, 35_273_001L, 1),
        });

        ReconciliationPlan plan = engine.BuildPlan(
            ProgressSnapshot.FromCompletedResearch(_catalog, Array.Empty<string>()),
            inventory,
            Array.Empty<long>(),
            SlotSettings.Prototype);

        Assert.Equal(1, plan.DesiredCapabilities.Level("research.recreation"));
        Assert.True(plan.GoalCompleted);
    }
}
