using TheUniversim.Archipelago.Core.Connection;
using TheUniversim.Archipelago.Core.Persistence;

namespace TheUniversim.Archipelago.Core.Tests.Persistence;

public sealed class WorldIdentityTests
{
    [Fact]
    public void Embedded_save_guid_and_authenticated_slot_form_the_world_identity()
    {
        Guid saveGuid = Guid.NewGuid();
        var server = new ServerSlotIdentity("seed-2026", 2, 7);

        WorldIdentity identity = WorldIdentity.Bind(saveGuid, server);

        Assert.Equal(saveGuid, identity.WorldGuid);
        Assert.Equal("seed-2026", identity.SeedName);
        Assert.Equal(2, identity.Team);
        Assert.Equal(7, identity.Slot);
        Assert.True(identity.Matches(server));
    }

    [Fact]
    public void Any_server_identity_difference_fails_closed()
    {
        WorldIdentity identity = WorldIdentity.Bind(
            Guid.NewGuid(),
            new ServerSlotIdentity("seed-2026", 2, 7));

        Assert.False(identity.Matches(new ServerSlotIdentity("other-seed", 2, 7)));
        Assert.False(identity.Matches(new ServerSlotIdentity("seed-2026", 3, 7)));
        Assert.False(identity.Matches(new ServerSlotIdentity("seed-2026", 2, 8)));
    }
}
