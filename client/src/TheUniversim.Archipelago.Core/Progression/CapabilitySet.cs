using System.Collections.ObjectModel;
using TheUniversim.Archipelago.Core.Catalog;

namespace TheUniversim.Archipelago.Core.Progression;

public interface IGameCapabilitySink
{
    void ReplaceCapabilities(CapabilitySet capabilities);
}

public sealed class CapabilitySet : IEquatable<CapabilitySet>
{
    public static CapabilitySet Empty { get; } = new CapabilitySet(
        new Dictionary<string, int>(StringComparer.Ordinal),
        Array.Empty<long>());

    private readonly IReadOnlyDictionary<string, int> _levels;

    private CapabilitySet(
        IDictionary<string, int> levels,
        IEnumerable<long> unknownItemIds)
    {
        _levels = new ReadOnlyDictionary<string, int>(
            new Dictionary<string, int>(levels, StringComparer.Ordinal));
        UnknownItemIds = new ReadOnlyCollection<long>(
            unknownItemIds.Distinct().OrderBy(id => id).ToArray());
    }

    public IReadOnlyCollection<string> Capabilities =>
        new ReadOnlyCollection<string>(_levels.Keys.OrderBy(
            capability => capability,
            StringComparer.Ordinal).ToArray());

    public IReadOnlyList<long> UnknownItemIds { get; }

    public bool Contains(string capability) => Level(capability) > 0;

    public int Level(string capability)
    {
        if (string.IsNullOrWhiteSpace(capability))
        {
            return 0;
        }

        return _levels.TryGetValue(capability, out int level) ? level : 0;
    }

    // A filler replaces each distinct starter in the shuffled pool.
    internal static int? PoolLimit(CatalogItem item, int starters) =>
        item.Capability == "bonus.faith" ? item.PoolCount + starters : item.PoolCount;

    internal static bool StartingTools(CatalogItem item, Connection.ReceivedItem receipt) =>
        receipt.LocationId == -2 && item.ApName is ("Primitive Tools - Gathering and Resources" or "Water Pump Blueprint" or "Well Blueprint" or "Creator Power - Lightning");

    public static CapabilitySet FromInventory(
        CatalogDocument catalog,
        InventorySnapshot inventory)
    {
        if (catalog is null)
        {
            throw new ArgumentNullException(nameof(catalog));
        }

        if (inventory is null)
        {
            throw new ArgumentNullException(nameof(inventory));
        }

        IReadOnlyDictionary<long, CatalogItem> itemsById = catalog.Items
            .Where(item => item.Kind == CatalogEntryKind.Addressable)
            .ToDictionary(item => item.Id!.Value);
        var levels = new Dictionary<string, int>(StringComparer.Ordinal);
        int starters = inventory.Items.Where(r =>
            itemsById.TryGetValue(r.ItemId, out var item) && StartingTools(item, r)).Select(r=>r.ItemId).Distinct().Count();
        var unknown = new HashSet<long>();
        foreach (Connection.ReceivedItem received in inventory.Items)
        {
            if (!itemsById.TryGetValue(received.ItemId, out CatalogItem? item)
                || string.IsNullOrWhiteSpace(item.Capability))
            {
                unknown.Add(received.ItemId);
                continue;
            }

            string capability = item.Capability!;
            int current = levels.TryGetValue(capability, out int existing)
                ? existing
                : 0;
            int itemLevel = item.ProgressiveLevel ?? 1;
            switch (item.DuplicateBehavior)
            {
                case "stack":
                    levels[capability] = checked(current + itemLevel);
                    break;
                case "progressive":
                    levels[capability] = Math.Min(
                        current + 1,
                        PoolLimit(item, starters) ?? itemLevel);
                    break;
                default:
                    levels[capability] = Math.Max(current, itemLevel);
                    break;
            }
        }

        return new CapabilitySet(levels, unknown);
    }

    public bool Equals(CapabilitySet? other)
    {
        if (other is null
            || _levels.Count != other._levels.Count
            || !UnknownItemIds.SequenceEqual(other.UnknownItemIds))
        {
            return false;
        }

        return _levels.All(pair =>
            other._levels.TryGetValue(pair.Key, out int level)
            && level == pair.Value);
    }

    public override bool Equals(object? obj) => Equals(obj as CapabilitySet);

    public override int GetHashCode()
    {
        unchecked
        {
            int hash = 17;
            foreach (KeyValuePair<string, int> pair in _levels.OrderBy(
                         pair => pair.Key,
                         StringComparer.Ordinal))
            {
                hash = (hash * 31) ^ StringComparer.Ordinal.GetHashCode(pair.Key);
                hash = (hash * 31) ^ pair.Value;
            }

            foreach (long unknown in UnknownItemIds)
            {
                hash = (hash * 31) ^ unknown.GetHashCode();
            }

            return hash;
        }
    }
}

public static class ResearchCapabilityPolicy
{
    public const string RecreationStableId = "Recreation";
    public const string RecreationCapability = "research.recreation";

    public static bool ApplyEligibility(
        string stableResearchId,
        bool vanillaEnabled,
        CapabilitySet capabilities,
        bool archipelagoWorldActive)
    {
        if (!vanillaEnabled)
        {
            return false;
        }

        if (!archipelagoWorldActive)
        {
            return true;
        }

        if (!string.Equals(
                stableResearchId,
                RecreationStableId,
                StringComparison.Ordinal))
        {
            return true;
        }

        return capabilities is not null
            && capabilities.Contains(RecreationCapability);
    }

    public static bool CanQueue(
        string stableResearchId,
        CapabilitySet capabilities,
        bool archipelagoWorldActive) =>
        !archipelagoWorldActive
        || !string.Equals(
            stableResearchId,
            RecreationStableId,
            StringComparison.Ordinal)
        || (capabilities is not null
            && capabilities.Contains(RecreationCapability));
}
