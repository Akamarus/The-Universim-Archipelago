using Newtonsoft.Json;
using TheUniversim.Archipelago.Core.Connection;

namespace TheUniversim.Archipelago.Core.Persistence;

public sealed class WorldIdentity : IEquatable<WorldIdentity>
{
    [JsonConstructor]
    public WorldIdentity(Guid worldGuid, string seedName, int team, int slot)
    {
        if (worldGuid == Guid.Empty)
        {
            throw new ArgumentException("World GUID must not be empty.", nameof(worldGuid));
        }

        if (string.IsNullOrWhiteSpace(seedName))
        {
            throw new ArgumentException("Seed name must not be empty.", nameof(seedName));
        }

        if (team < 0 || slot < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(team));
        }

        WorldGuid = worldGuid;
        SeedName = seedName;
        Team = team;
        Slot = slot;
    }

    [JsonProperty("world_guid")]
    public Guid WorldGuid { get; }

    [JsonProperty("seed_name")]
    public string SeedName { get; }

    [JsonProperty("team")]
    public int Team { get; }

    [JsonProperty("slot")]
    public int Slot { get; }

    public static WorldIdentity Bind(
        Guid worldGuid,
        ServerSlotIdentity serverIdentity)
    {
        if (serverIdentity is null)
        {
            throw new ArgumentNullException(nameof(serverIdentity));
        }

        return new WorldIdentity(
            worldGuid,
            serverIdentity.SeedName,
            serverIdentity.Team,
            serverIdentity.Slot);
    }

    public bool Matches(ServerSlotIdentity serverIdentity) =>
        serverIdentity is not null
        && SeedName == serverIdentity.SeedName
        && Team == serverIdentity.Team
        && Slot == serverIdentity.Slot;

    public bool Equals(WorldIdentity? other) =>
        other is not null
        && WorldGuid == other.WorldGuid
        && SeedName == other.SeedName
        && Team == other.Team
        && Slot == other.Slot;

    public override bool Equals(object? obj) => Equals(obj as WorldIdentity);

    public override int GetHashCode()
    {
        unchecked
        {
            int hash = WorldGuid.GetHashCode();
            hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(SeedName);
            hash = (hash * 397) ^ Team;
            hash = (hash * 397) ^ Slot;
            return hash;
        }
    }
}
