using TheUniversim.Archipelago.Core.Catalog;
using TheUniversim.Archipelago.Core.Connection;
using TheUniversim.Archipelago.Core.Persistence;
using TheUniversim.Archipelago.Core.Progression;
using TheUniversim.Archipelago.Core.Reconciliation;

namespace TheUniversim.Archipelago.Core.Tests.Reconciliation;

public sealed class WorldReconciliationStateTests
{
    private readonly CatalogDocument _catalog = CatalogLoader.LoadEmbedded();

    [Fact]
    public void Game_progress_is_journaled_offline_then_submitted_after_matching_login()
    {
        WorldIdentity identity = Identity();
        var state = State(identity);

        ReconciliationUpdate offline = state.ObserveProgress(Progress("Primitive Tools"));

        Assert.True(offline.JournalChanged);
        Assert.Null(offline.Plan);
        Assert.Equal(new[] { 35_273_001L }, state.Journal.PendingCheckIds);

        ReconciliationUpdate online = state.ApplyLogin(Login(identity));

        Assert.False(online.JournalChanged);
        Assert.Equal(new[] { 35_273_001L }, online.Plan?.MissingServerChecks);
    }

    [Fact]
    public void Mismatched_login_cannot_replace_cached_capabilities_or_authenticate()
    {
        WorldIdentity identity = Identity();
        var cachedInventory = new InventorySnapshot(new[]
        {
            new ReceivedItem(35_272_001L, 0, 0),
        });
        var state = State(identity, cachedInventory);
        var mismatch = new WorldIdentity(
            identity.WorldGuid,
            "other-seed",
            identity.Team,
            identity.Slot);

        Assert.Throws<InvalidOperationException>(() => state.ApplyLogin(Login(mismatch)));

        Assert.False(state.IsAuthenticated);
        Assert.True(state.CurrentCapabilities.Contains("research.recreation"));
    }

    [Fact]
    public void Authoritative_server_acknowledgement_clears_journal_and_submission()
    {
        WorldIdentity identity = Identity();
        var journal = new CheckJournal(identity, new[] { 35_273_001L });
        var state = State(identity, journal: journal);
        state.ObserveProgress(Progress("Primitive Tools"));
        state.ApplyLogin(Login(identity));

        ReconciliationUpdate update = state.ApplyServerChecks(new[] { 35_273_001L });

        Assert.True(update.JournalChanged);
        Assert.Empty(state.Journal.PendingCheckIds);
        Assert.Empty(update.Plan?.MissingServerChecks ?? Array.Empty<long>());
    }

    [Fact]
    public void Reconnect_replaces_inventory_and_revokes_capabilities_that_are_absent()
    {
        WorldIdentity identity = Identity();
        var state = State(identity);
        state.ObserveProgress(Progress());
        state.ApplyLogin(Login(identity, 35_272_001L));
        Assert.True(state.CurrentCapabilities.Contains("research.recreation"));

        state.Disconnect();
        ReconciliationUpdate reconnected = state.ApplyLogin(Login(identity));

        Assert.False(state.CurrentCapabilities.Contains("research.recreation"));
        Assert.False(reconnected.Plan?.DesiredCapabilities.Contains("research.recreation"));
    }

    [Fact]
    public void Durable_journal_remains_submittable_when_current_scan_is_empty()
    {
        WorldIdentity identity = Identity();
        var journal = new CheckJournal(identity, new[] { 35_273_001L });
        var state = State(identity, journal: journal);
        state.ObserveProgress(Progress());

        ReconciliationUpdate update = state.ApplyLogin(Login(identity));

        Assert.Equal(new[] { 35_273_001L }, update.Plan?.MissingServerChecks);
    }

    private WorldReconciliationState State(
        WorldIdentity identity,
        InventorySnapshot? cachedInventory = null,
        CheckJournal? journal = null) =>
        new WorldReconciliationState(
            _catalog,
            identity,
            journal ?? new CheckJournal(identity, Array.Empty<long>()),
            cachedInventory ?? new InventorySnapshot(Array.Empty<ReceivedItem>()),
            Array.Empty<long>(),
            SlotSettings.Prototype);

    private ProgressSnapshot Progress(params string[] completedResearch) =>
        ProgressSnapshot.FromCompletedResearch(_catalog, completedResearch);

    private static LoginSnapshot Login(
        WorldIdentity identity,
        params long[] itemIds) =>
        new LoginSnapshot(
            Array.Empty<long>(),
            new ReceivedItemsSnapshot(itemIds.Select(id => new ReceivedItem(id, 0, 0))),
            new Dictionary<string, object>(),
            new ServerSlotIdentity(identity.SeedName, identity.Team, identity.Slot));

    private static WorldIdentity Identity() =>
        new WorldIdentity(Guid.NewGuid(), "seed-2026", 2, 7);
}
