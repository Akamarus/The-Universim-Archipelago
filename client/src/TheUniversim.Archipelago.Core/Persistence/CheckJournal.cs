using System.Collections.ObjectModel;
using Newtonsoft.Json;

namespace TheUniversim.Archipelago.Core.Persistence;

public sealed class CheckJournal
{
    public const int CurrentSchemaVersion = 1;

    private readonly SortedSet<long> _pending;

    public CheckJournal(WorldIdentity identity, IEnumerable<long> pendingCheckIds)
    {
        Identity = identity ?? throw new ArgumentNullException(nameof(identity));
        _pending = new SortedSet<long>(
            pendingCheckIds ?? throw new ArgumentNullException(nameof(pendingCheckIds)));
    }

    public WorldIdentity Identity { get; }

    public IReadOnlyList<long> PendingCheckIds => new ReadOnlyCollection<long>(
        _pending.ToArray());

    public bool Observe(long locationId)
    {
        if (locationId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(locationId));
        }

        return _pending.Add(locationId);
    }

    public int Acknowledge(IEnumerable<long> authoritativeServerChecks)
    {
        if (authoritativeServerChecks is null)
        {
            throw new ArgumentNullException(nameof(authoritativeServerChecks));
        }

        int removed = 0;
        foreach (long locationId in authoritativeServerChecks)
        {
            if (_pending.Remove(locationId))
            {
                removed++;
            }
        }

        return removed;
    }

    public void RequireIdentity(WorldIdentity identity)
    {
        if (!Identity.Equals(identity))
        {
            throw new InvalidOperationException(
                "The check journal belongs to a different world, seed, team, or slot.");
        }
    }

    public string Serialize() => JsonConvert.SerializeObject(
        new JournalDocument
        {
            SchemaVersion = CurrentSchemaVersion,
            Identity = Identity,
            PendingCheckIds = _pending.ToArray(),
        },
        Formatting.Indented);

    public static CheckJournal Deserialize(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Journal JSON must not be empty.");
        }

        try
        {
            JournalDocument document = JsonConvert.DeserializeObject<JournalDocument>(
                                           json,
                                           new JsonSerializerSettings
                                           {
                                               MissingMemberHandling = MissingMemberHandling.Error,
                                           })
                                       ?? throw new InvalidDataException(
                                           "Journal JSON produced no document.");
            if (document.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException(
                    $"Unsupported journal schema {document.SchemaVersion}.");
            }

            if (document.Identity is null || document.PendingCheckIds is null)
            {
                throw new InvalidDataException("Journal is missing required state.");
            }

            if (document.PendingCheckIds.Any(id => id <= 0))
            {
                throw new InvalidDataException("Journal contains an invalid location ID.");
            }

            return new CheckJournal(document.Identity, document.PendingCheckIds);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("Journal JSON is invalid.", exception);
        }
    }

    private sealed class JournalDocument
    {
        [JsonProperty("schema_version", Required = Required.Always)]
        public int SchemaVersion { get; set; }

        [JsonProperty("identity", Required = Required.Always)]
        public WorldIdentity? Identity { get; set; }

        [JsonProperty("pending_check_ids", Required = Required.Always)]
        public long[]? PendingCheckIds { get; set; }
    }
}
