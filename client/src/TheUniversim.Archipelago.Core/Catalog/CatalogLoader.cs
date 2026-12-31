using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TheUniversim.Archipelago.Core.Catalog;

public sealed class CatalogLoader
{
    public const string EmbeddedCatalogSha256 =
        "4545E86A8F57BE05D7BD436C76418FAEA156C2BBEC89DC3367A69467F8119706";

    private static readonly HashSet<string> ReleaseTiers =
        new HashSet<string>(new[] { "prototype", "mvp", "full" }, StringComparer.Ordinal);
    private static readonly HashSet<string> DuplicateBehaviors =
        new HashSet<string>(
            new[] { "no_effect", "stack", "progressive", "convert_to_filler" },
            StringComparer.Ordinal);
    private static readonly HashSet<string> Categories =
        new HashSet<string>(
            new[] { "research", "building", "population", "production", "civilization", "quest", "expedition", "space", "launch", "event" },
            StringComparer.Ordinal);
    private static readonly HashSet<string> Eras =
        new HashSet<string>(new[] { "stone", "medieval", "modern", "space", "any" }, StringComparer.Ordinal);
    private static readonly HashSet<string> Detectors =
        new HashSet<string>(
            new[] { "research_completed", "building_completed", "population_threshold", "production_threshold", "civilization_threshold", "quest_completed", "expedition_completed", "launch_completed", "generation_event" },
            StringComparer.Ordinal);
    private static readonly IReadOnlyDictionary<string, CatalogItemClassification> Classifications =
        new Dictionary<string, CatalogItemClassification>(StringComparer.Ordinal)
        {
            ["progression"] = CatalogItemClassification.Progression,
            ["progression_skip_balancing"] = CatalogItemClassification.ProgressionSkipBalancing,
            ["progression_useful"] = CatalogItemClassification.ProgressionUseful,
            ["useful"] = CatalogItemClassification.Useful,
            ["filler"] = CatalogItemClassification.Filler,
            ["trap"] = CatalogItemClassification.Trap,
        };

    private readonly string _expectedGame;
    private readonly int _supportedVersion;
    private readonly string? _expectedCanonicalSha256;

    public CatalogLoader(
        string expectedGame,
        int supportedVersion,
        string? expectedCanonicalSha256)
    {
        _expectedGame = expectedGame ?? throw new ArgumentNullException(nameof(expectedGame));
        _supportedVersion = supportedVersion;
        _expectedCanonicalSha256 = expectedCanonicalSha256;
    }

    public CatalogDocument Load(Stream json)
    {
        if (json is null)
        {
            throw new ArgumentNullException(nameof(json));
        }

        JObject root;
        try
        {
            using var reader = new StreamReader(
                json,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                detectEncodingFromByteOrderMarks: true,
                bufferSize: 4096,
                leaveOpen: true);
            root = JObject.Parse(reader.ReadToEnd());
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("Catalog is not valid JSON.", exception);
        }

        string canonicalSha256 = ComputeCanonicalSha256(root);
        if (_expectedCanonicalSha256 is not null
            && !string.Equals(
                canonicalSha256,
                _expectedCanonicalSha256,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                $"Catalog checksum mismatch: expected {_expectedCanonicalSha256}, got {canonicalSha256}.");
        }

        RequireOnlyProperties(
            root,
            "catalog_version",
            "game",
            "id_status",
            "capabilities",
            "items",
            "locations");
        int version = RequirePositiveInteger(root, "catalog_version");
        if (version != _supportedVersion)
        {
            throw new InvalidDataException(
                $"Unsupported catalog version {version}; expected {_supportedVersion}.");
        }

        string game = RequireString(root, "game");
        if (!string.Equals(game, _expectedGame, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"Catalog game mismatch: expected '{_expectedGame}', got '{game}'.");
        }

        string idStatus = RequireOneOf(root, "id_status", "provisional", "frozen");
        string[] capabilities = RequireStringArray(root, "capabilities");
        EnsureUnique(capabilities, "capability");
        var capabilitySet = new HashSet<string>(capabilities, StringComparer.Ordinal);
        JArray itemArray = RequireArray(root, "items");
        JArray locationArray = RequireArray(root, "locations");

        var ids = new HashSet<long>();
        var itemNames = new HashSet<string>(StringComparer.Ordinal);
        var locationNames = new HashSet<string>(StringComparer.Ordinal);
        CatalogItem[] items = itemArray
            .Select(token => ParseItem(RequireObject(token, "item"), capabilitySet, ids, itemNames))
            .ToArray();
        CatalogLocation[] locations = locationArray
            .Select(token => ParseLocation(RequireObject(token, "location"), capabilitySet, ids, locationNames))
            .ToArray();

        return new CatalogDocument(
            version,
            game,
            idStatus,
            canonicalSha256,
            capabilities,
            items,
            locations);
    }

    public static CatalogDocument LoadEmbedded()
    {
        Stream? stream = typeof(CatalogLoader).Assembly.GetManifestResourceStream(
            "TheUniversim.Archipelago.Catalog.json");
        if (stream is null)
        {
            throw new InvalidDataException("Embedded catalog resource is missing.");
        }

        using (stream)
        {
            return new CatalogLoader(
                "The Universim",
                1,
                EmbeddedCatalogSha256).Load(stream);
        }
    }

    private static CatalogItem ParseItem(
        JObject item,
        ISet<string> capabilities,
        ISet<long> ids,
        ISet<string> names)
    {
        CatalogEntryKind kind = RequireKind(item);
        string name = RequireString(item, "ap_name");
        RequireUniqueName(names, name, "item");
        CatalogItemClassification classification = RequireClassification(item);
        string releaseTier = RequireSetValue(item, "release_tier", ReleaseTiers);

        if (kind == CatalogEntryKind.Event)
        {
            RequireOnlyProperties(item, "kind", "id", "ap_name", "classification", "release_tier");
            RequireNull(item, "id", "event id");
            return new CatalogItem(kind, null, name, classification, null, null, null, null, releaseTier);
        }

        RequireOnlyProperties(
            item,
            "kind",
            "id",
            "ap_name",
            "classification",
            "capability",
            "progressive_level",
            "pool_count",
            "duplicate_behavior",
            "release_tier");
        long id = RequireId(item, ids);
        string capability = RequireString(item, "capability");
        if (!capabilities.Contains(capability))
        {
            throw new InvalidDataException(
                $"Item '{name}' references undefined capability '{capability}'.");
        }

        int progressiveLevel = RequirePositiveInteger(item, "progressive_level");
        int poolCount = RequirePositiveInteger(item, "pool_count");
        string duplicateBehavior = RequireSetValue(
            item,
            "duplicate_behavior",
            DuplicateBehaviors);
        return new CatalogItem(
            kind,
            id,
            name,
            classification,
            capability,
            progressiveLevel,
            poolCount,
            duplicateBehavior,
            releaseTier);
    }

    private static CatalogLocation ParseLocation(
        JObject location,
        ISet<string> capabilities,
        ISet<long> ids,
        ISet<string> names)
    {
        CatalogEntryKind kind = RequireKind(location);
        string name = RequireString(location, "ap_name");
        RequireUniqueName(names, name, "location");
        string category = RequireSetValue(location, "category", Categories);
        string era = RequireSetValue(location, "era", Eras);
        string detector = RequireSetValue(location, "detector", Detectors);
        string[] requiredCapabilities = RequireStringArray(location, "requires");
        EnsureUnique(requiredCapabilities, $"required capability on location '{name}'");
        foreach (string capability in requiredCapabilities)
        {
            if (!capabilities.Contains(capability))
            {
                throw new InvalidDataException(
                    $"Location '{name}' references undefined capability '{capability}'.");
            }
        }

        string releaseTier = RequireSetValue(location, "release_tier", ReleaseTiers);
        if (kind == CatalogEntryKind.Event)
        {
            RequireOnlyProperties(
                location,
                "kind",
                "id",
                "ap_name",
                "category",
                "era",
                "detector",
                "requires",
                "release_tier");
            RequireNull(location, "id", "event id");
            var expectedDetector = name == "Launch First Colony Rocket" ? "launch_completed" : "generation_event";
            if (detector != expectedDetector)
            {
                throw new InvalidDataException(
                    $"Event location '{name}' must use {expectedDetector} detector.");
            }

            return new CatalogLocation(
                kind,
                null,
                name,
                category,
                era,
                null,
                detector,
                requiredCapabilities,
                releaseTier);
        }

        RequireOnlyProperties(
            location,
            "kind",
            "id",
            "ap_name",
            "category",
            "era",
            "game_id",
            "detector",
            "requires",
            "release_tier");
        long id = RequireId(location, ids);
        string gameId = RequireString(location, "game_id");
        return new CatalogLocation(
            kind,
            id,
            name,
            category,
            era,
            gameId,
            detector,
            requiredCapabilities,
            releaseTier);
    }

    private static string ComputeCanonicalSha256(JToken token)
    {
        string canonical = Canonicalize(token).ToString(
            Formatting.None,
            Array.Empty<JsonConverter>());
        using SHA256 sha256 = SHA256.Create();
        byte[] hash = sha256.ComputeHash(Encoding.UTF8.GetBytes(canonical));
        return BitConverter.ToString(hash).Replace("-", string.Empty);
    }

    private static JToken Canonicalize(JToken token)
    {
        if (token is JObject objectToken)
        {
            var canonicalObject = new JObject();
            foreach (JProperty property in objectToken.Properties().OrderBy(
                         property => property.Name,
                         StringComparer.Ordinal))
            {
                canonicalObject.Add(property.Name, Canonicalize(property.Value));
            }

            return canonicalObject;
        }

        if (token is JArray arrayToken)
        {
            return new JArray(arrayToken.Select(Canonicalize));
        }

        return token.DeepClone();
    }

    private static JObject RequireObject(JToken token, string label) =>
        token as JObject
        ?? throw new InvalidDataException($"Catalog {label} entry must be an object.");

    private static JArray RequireArray(JObject value, string property) =>
        value[property] as JArray
        ?? throw new InvalidDataException($"Catalog property '{property}' must be an array.");

    private static string[] RequireStringArray(JObject value, string property)
    {
        JArray array = RequireArray(value, property);
        return array.Select(token => RequireStringToken(token, property))
            .ToArray();
    }

    private static string RequireString(JObject value, string property)
    {
        JToken? token = value[property];
        if (token?.Type != JTokenType.String || string.IsNullOrWhiteSpace((string?)token))
        {
            throw new InvalidDataException(
                $"Catalog property '{property}' must be a non-empty string.");
        }

        return token.Value<string>()!;
    }

    private static string RequireStringToken(JToken token, string property)
    {
        string? result = token.Type == JTokenType.String
            ? token.Value<string>()
            : null;
        if (string.IsNullOrWhiteSpace(result))
        {
            throw new InvalidDataException(
                $"Catalog property '{property}' must contain non-empty strings.");
        }

        return result!;
    }

    private static int RequirePositiveInteger(JObject value, string property)
    {
        JToken? token = value[property];
        if (token?.Type != JTokenType.Integer)
        {
            throw new InvalidDataException(
                $"Catalog property '{property}' must be a positive integer.");
        }

        long number = (long)token;
        if (number < 1 || number > int.MaxValue)
        {
            throw new InvalidDataException(
                $"Catalog property '{property}' must be between 1 and {int.MaxValue}.");
        }

        return (int)number;
    }

    private static long RequireId(JObject value, ISet<long> ids)
    {
        long id = RequirePositiveInteger(value, "id");
        if (!ids.Add(id))
        {
            throw new InvalidDataException($"Catalog contains duplicate numeric id {id}.");
        }

        return id;
    }

    private static CatalogEntryKind RequireKind(JObject value)
    {
        string kind = RequireString(value, "kind");
        if (kind == "addressable")
        {
            return CatalogEntryKind.Addressable;
        }

        if (kind == "event")
        {
            return CatalogEntryKind.Event;
        }

        throw new InvalidDataException($"Unknown catalog entry kind '{kind}'.");
    }

    private static CatalogItemClassification RequireClassification(JObject value)
    {
        string classification = RequireString(value, "classification");
        if (!Classifications.TryGetValue(classification, out CatalogItemClassification parsed))
        {
            throw new InvalidDataException(
                $"Unknown item classification '{classification}'.");
        }

        return parsed;
    }

    private static string RequireOneOf(
        JObject value,
        string property,
        params string[] allowed) =>
        RequireSetValue(
            value,
            property,
            new HashSet<string>(allowed, StringComparer.Ordinal));

    private static string RequireSetValue(
        JObject value,
        string property,
        ISet<string> allowed)
    {
        string result = RequireString(value, property);
        if (!allowed.Contains(result))
        {
            throw new InvalidDataException(
                $"Unknown {property} value '{result}'.");
        }

        return result;
    }

    private static void RequireNull(JObject value, string property, string label)
    {
        if (!value.TryGetValue(property, out JToken? token) || token.Type != JTokenType.Null)
        {
            throw new InvalidDataException($"Catalog {label} must be null.");
        }
    }

    private static void RequireOnlyProperties(JObject value, params string[] allowed)
    {
        var allowedSet = new HashSet<string>(allowed, StringComparer.Ordinal);
        JProperty? unknown = value.Properties().FirstOrDefault(property =>
            !allowedSet.Contains(property.Name));
        if (unknown is not null)
        {
            throw new InvalidDataException(
                $"Unknown catalog property '{unknown.Name}'.");
        }
    }

    private static void RequireUniqueName(
        ISet<string> names,
        string name,
        string kind)
    {
        if (!names.Add(name))
        {
            throw new InvalidDataException($"Catalog contains duplicate {kind} name '{name}'.");
        }
    }

    private static void EnsureUnique(IEnumerable<string> values, string label)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string value in values)
        {
            if (!seen.Add(value))
            {
                throw new InvalidDataException($"Catalog contains duplicate {label} '{value}'.");
            }
        }
    }
}
