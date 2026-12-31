using TheUniversim.Archipelago.Core.Persistence;

namespace TheUniversim.Archipelago.Core.Tests.Persistence;

public sealed class ClientSidecarTests
{
    [Fact]
    public void Cache_round_trip_preserves_identity_inventory_and_checks_without_password()
    {
        var identity = new WorldIdentity(Guid.NewGuid(), "seed-123", 1, 2);
        var sidecar = new ClientSidecar(
            identity,
            "stable-client-id",
            "localhost",
            38281,
            "Universim Prototype",
            1,
            new[] { 35_272_001L },
            new[] { 35_273_001L },
            "0.1.0",
            "catalog-sha",
            "game-sha");

        string json = sidecar.Serialize();
        ClientSidecar restored = ClientSidecar.Deserialize(json);

        Assert.Equal(sidecar, restored);
        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        Assert.True(restored.Matches(identity));
        Assert.False(restored.Matches(new WorldIdentity(Guid.NewGuid(), "seed-123", 1, 2)));
    }

    [Fact]
    public void Journal_remains_pending_until_authoritative_acknowledgment()
    {
        var identity = new WorldIdentity(Guid.NewGuid(), "seed-123", 1, 2);
        var journal = new CheckJournal(identity, Array.Empty<long>());

        Assert.True(journal.Observe(35_273_001L));
        Assert.False(journal.Observe(35_273_001L));
        Assert.Equal(new[] { 35_273_001L }, journal.PendingCheckIds);

        Assert.Equal(0, journal.Acknowledge(Array.Empty<long>()));
        Assert.Single(journal.PendingCheckIds);
        Assert.Equal(1, journal.Acknowledge(new[] { 35_273_001L }));
        Assert.Empty(journal.PendingCheckIds);
    }

    [Fact]
    public void Journal_rejects_acknowledgment_from_another_world_identity()
    {
        var identity = new WorldIdentity(Guid.NewGuid(), "seed-123", 1, 2);
        var journal = new CheckJournal(identity, new[] { 35_273_001L });

        Assert.Throws<InvalidOperationException>(() => journal.RequireIdentity(
            new WorldIdentity(Guid.NewGuid(), "seed-123", 1, 2)));
        Assert.Single(journal.PendingCheckIds);
    }
}
