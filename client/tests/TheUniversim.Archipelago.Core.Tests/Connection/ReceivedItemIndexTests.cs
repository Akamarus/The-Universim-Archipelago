using TheUniversim.Archipelago.Core.Connection;

namespace TheUniversim.Archipelago.Core.Tests.Connection;

public sealed class ReceivedItemIndexTests
{
    [Fact]
    public void Index_zero_replaces_the_complete_inventory()
    {
        var accumulator = new ReceivedItemAccumulator();
        accumulator.Apply(new ReceivedItemsBatch(0, new[] { Item(1), Item(2) }));

        ReceivedItemsApplyResult result = accumulator.Apply(
            new ReceivedItemsBatch(0, new[] { Item(9) }));

        Assert.True(result.Changed);
        Assert.False(result.SyncRequired);
        Assert.Equal(new[] { 9L }, result.Snapshot.Items.Select(item => item.ItemId));
        Assert.Equal(1, result.Snapshot.NextIndex);
    }

    [Fact]
    public void Exact_continuation_appends_items_once()
    {
        var accumulator = new ReceivedItemAccumulator();
        accumulator.Apply(new ReceivedItemsBatch(0, new[] { Item(1) }));

        ReceivedItemsApplyResult result = accumulator.Apply(
            new ReceivedItemsBatch(1, new[] { Item(2), Item(3) }));

        Assert.True(result.Changed);
        Assert.False(result.SyncRequired);
        Assert.Equal(new[] { 1L, 2L, 3L }, result.Snapshot.Items.Select(item => item.ItemId));
        Assert.Equal(3, result.Snapshot.NextIndex);
    }

    [Fact]
    public void Matching_overlap_and_replay_do_not_duplicate_items()
    {
        var accumulator = new ReceivedItemAccumulator();
        accumulator.Apply(new ReceivedItemsBatch(0, new[] { Item(1), Item(2), Item(3) }));

        ReceivedItemsApplyResult overlap = accumulator.Apply(
            new ReceivedItemsBatch(1, new[] { Item(2), Item(3), Item(4) }));
        ReceivedItemsApplyResult replay = accumulator.Apply(
            new ReceivedItemsBatch(1, new[] { Item(2), Item(3), Item(4) }));

        Assert.False(overlap.SyncRequired);
        Assert.Equal(new[] { 1L, 2L, 3L, 4L }, overlap.Snapshot.Items.Select(item => item.ItemId));
        Assert.False(replay.Changed);
        Assert.Equal(4, replay.Snapshot.NextIndex);
    }

    [Fact]
    public void Gap_or_conflicting_overlap_requests_sync_without_mutating_inventory()
    {
        var accumulator = new ReceivedItemAccumulator();
        accumulator.Apply(new ReceivedItemsBatch(0, new[] { Item(1), Item(2) }));

        ReceivedItemsApplyResult gap = accumulator.Apply(
            new ReceivedItemsBatch(3, new[] { Item(4) }));
        ReceivedItemsApplyResult conflict = accumulator.Apply(
            new ReceivedItemsBatch(1, new[] { Item(99) }));

        Assert.True(gap.SyncRequired);
        Assert.True(conflict.SyncRequired);
        Assert.Equal(new[] { 1L, 2L }, accumulator.Snapshot.Items.Select(item => item.ItemId));
    }

    private static ReceivedItem Item(long id) => new ReceivedItem(id, 35_273_001, 1);
}
