using System.Collections.ObjectModel;
using Newtonsoft.Json;

namespace TheUniversim.Archipelago.Core.Persistence;

public sealed class ClientSidecar : IEquatable<ClientSidecar>
{
    public const int CurrentSchemaVersion = 1;

    [JsonConstructor]
    public ClientSidecar(
        WorldIdentity identity,
        string clientId,
        string host,
        int port,
        string slotName,
        int receivedItemIndex,
        IEnumerable<long> receivedItemIds,
        IEnumerable<long> acknowledgedCheckIds,
        string clientVersion,
        string catalogSha256,
        string gameFingerprint,
        int schemaVersion = CurrentSchemaVersion)
    {
        if (schemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Unsupported sidecar schema {schemaVersion}.");
        }

        Identity = identity ?? throw new ArgumentNullException(nameof(identity));
        ClientId = RequireText(clientId, nameof(clientId));
        Host = RequireText(host, nameof(host));
        if (port < 1 || port > 65_535)
        {
            throw new ArgumentOutOfRangeException(nameof(port));
        }

        Port = port;
        SlotName = RequireText(slotName, nameof(slotName));
        if (receivedItemIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(receivedItemIndex));
        }

        ReceivedItemIndex = receivedItemIndex;
        ReceivedItemIds = new ReadOnlyCollection<long>(
            (receivedItemIds ?? throw new ArgumentNullException(nameof(receivedItemIds)))
            .ToArray());
        if (ReceivedItemIds.Count != ReceivedItemIndex)
        {
            throw new InvalidDataException(
                "Received item index must equal the complete inventory length.");
        }

        AcknowledgedCheckIds = new ReadOnlyCollection<long>(
            (acknowledgedCheckIds
                ?? throw new ArgumentNullException(nameof(acknowledgedCheckIds)))
            .Distinct()
            .OrderBy(id => id)
            .ToArray());
        ClientVersion = RequireText(clientVersion, nameof(clientVersion));
        CatalogSha256 = RequireText(catalogSha256, nameof(catalogSha256));
        GameFingerprint = RequireText(gameFingerprint, nameof(gameFingerprint));
        SchemaVersion = schemaVersion;
    }

    [JsonProperty("schema_version", Order = 1)]
    public int SchemaVersion { get; }

    [JsonProperty("identity", Order = 2)]
    public WorldIdentity Identity { get; }

    [JsonProperty("client_id", Order = 3)]
    public string ClientId { get; }

    [JsonProperty("host", Order = 4)]
    public string Host { get; }

    [JsonProperty("port", Order = 5)]
    public int Port { get; }

    [JsonProperty("slot_name", Order = 6)]
    public string SlotName { get; }

    [JsonProperty("received_item_index", Order = 7)]
    public int ReceivedItemIndex { get; }

    [JsonProperty("received_item_ids", Order = 8)]
    public IReadOnlyList<long> ReceivedItemIds { get; }

    [JsonProperty("acknowledged_check_ids", Order = 9)]
    public IReadOnlyList<long> AcknowledgedCheckIds { get; }

    [JsonProperty("client_version", Order = 10)]
    public string ClientVersion { get; }

    [JsonProperty("catalog_sha256", Order = 11)]
    public string CatalogSha256 { get; }

    [JsonProperty("game_fingerprint", Order = 12)]
    public string GameFingerprint { get; }

    public bool Matches(WorldIdentity identity) => Identity.Equals(identity);

    public string Serialize() => JsonConvert.SerializeObject(
        this,
        Formatting.Indented);

    public static ClientSidecar Deserialize(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Sidecar JSON must not be empty.");
        }

        try
        {
            return JsonConvert.DeserializeObject<ClientSidecar>(
                       json,
                       new JsonSerializerSettings
                       {
                           MissingMemberHandling = MissingMemberHandling.Error,
                       })
                   ?? throw new InvalidDataException("Sidecar JSON produced no document.");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("Sidecar JSON is invalid.", exception);
        }
    }

    public bool Equals(ClientSidecar? other) =>
        other is not null
        && SchemaVersion == other.SchemaVersion
        && Identity.Equals(other.Identity)
        && ClientId == other.ClientId
        && Host == other.Host
        && Port == other.Port
        && SlotName == other.SlotName
        && ReceivedItemIndex == other.ReceivedItemIndex
        && ReceivedItemIds.SequenceEqual(other.ReceivedItemIds)
        && AcknowledgedCheckIds.SequenceEqual(other.AcknowledgedCheckIds)
        && ClientVersion == other.ClientVersion
        && CatalogSha256 == other.CatalogSha256
        && GameFingerprint == other.GameFingerprint;

    public override bool Equals(object? obj) => Equals(obj as ClientSidecar);

    public override int GetHashCode() => Identity.GetHashCode();

    private static string RequireText(string value, string parameterName) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Value must not be empty.", parameterName)
            : value;
}
