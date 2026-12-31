using System.Collections.ObjectModel;
using TheUniversim.Archipelago.Core.Connection;

namespace TheUniversim.Archipelago.Core.Progression;

public sealed class InventorySnapshot : IEquatable<InventorySnapshot>
{
    public InventorySnapshot(IEnumerable<ReceivedItem> items)
    {
        Items = new ReadOnlyCollection<ReceivedItem>(
            (items ?? throw new ArgumentNullException(nameof(items))).ToArray());
    }

    public IReadOnlyList<ReceivedItem> Items { get; }

    public int NextIndex => Items.Count;

    public static InventorySnapshot FromReceivedItems(ReceivedItemsSnapshot snapshot)
    {
        if (snapshot is null)
        {
            throw new ArgumentNullException(nameof(snapshot));
        }

        return new InventorySnapshot(snapshot.Items);
    }

    public bool Equals(InventorySnapshot? other) =>
        other is not null && Items.SequenceEqual(other.Items);

    public override bool Equals(object? obj) => Equals(obj as InventorySnapshot);

    public override int GetHashCode()
    {
        unchecked
        {
            int hash = 17;
            foreach (ReceivedItem item in Items)
            {
                hash = (hash * 31) ^ item.GetHashCode();
            }

            return hash;
        }
    }
}
