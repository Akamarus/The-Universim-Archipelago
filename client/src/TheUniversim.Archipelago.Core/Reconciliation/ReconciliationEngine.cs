using TheUniversim.Archipelago.Core.Catalog;
using TheUniversim.Archipelago.Core.Progression;

namespace TheUniversim.Archipelago.Core.Reconciliation;

public sealed class ReconciliationEngine
{
    private readonly CatalogDocument _catalog;

    public ReconciliationEngine(CatalogDocument catalog)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
    }

    public ReconciliationPlan BuildPlan(
        ProgressSnapshot game,
        InventorySnapshot inventory,
        IReadOnlyCollection<long> serverChecks,
        SlotSettings slot)
    {
        if (game is null)
        {
            throw new ArgumentNullException(nameof(game));
        }

        if (serverChecks is null)
        {
            throw new ArgumentNullException(nameof(serverChecks));
        }

        if (slot is null)
        {
            throw new ArgumentNullException(nameof(slot));
        }

        var acknowledged = new HashSet<long>(serverChecks);
        long[] missing = game.CompletedLocationIds
            .Where(id => !acknowledged.Contains(id))
            .ToArray();
        CapabilitySet capabilities = CapabilitySet.FromInventory(_catalog, inventory);
        bool goalCompleted = IsGoalCompleted(slot, capabilities);
        return new ReconciliationPlan(missing, capabilities, goalCompleted);
    }

    private bool IsGoalCompleted(
        SlotSettings slot,
        CapabilitySet capabilities)
    {
        if (slot.Goal != "prototype_complete")
        {
            return false;
        }

        CatalogLocation? goal = _catalog.Locations.SingleOrDefault(location =>
            location.Kind == CatalogEntryKind.Event
            && location.ApName == "Prototype Complete");
        return goal is not null
            && goal.RequiredCapabilities.All(capabilities.Contains);
    }
}
