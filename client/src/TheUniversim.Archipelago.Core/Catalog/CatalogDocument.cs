using System.Collections.ObjectModel;

namespace TheUniversim.Archipelago.Core.Catalog;

public sealed class CatalogDocument
{
    internal CatalogDocument(
        int catalogVersion,
        string game,
        string idStatus,
        string canonicalSha256,
        IEnumerable<string> capabilities,
        IEnumerable<CatalogItem> items,
        IEnumerable<CatalogLocation> locations)
    {
        CatalogVersion = catalogVersion;
        Game = game;
        IdStatus = idStatus;
        CanonicalSha256 = canonicalSha256;
        Capabilities = new ReadOnlyCollection<string>(capabilities.ToArray());
        Items = new ReadOnlyCollection<CatalogItem>(items.ToArray());
        Locations = new ReadOnlyCollection<CatalogLocation>(locations.ToArray());
        AddressableItemIds = new ReadOnlyDictionary<string, long>(Items
            .Where(item => item.Kind == CatalogEntryKind.Addressable)
            .ToDictionary(item => item.ApName, item => item.Id!.Value, StringComparer.Ordinal));
        AddressableLocationIds = new ReadOnlyDictionary<string, long>(Locations
            .Where(location => location.Kind == CatalogEntryKind.Addressable)
            .ToDictionary(
                location => location.ApName,
                location => location.Id!.Value,
                StringComparer.Ordinal));
    }

    public int CatalogVersion { get; }

    public string Game { get; }

    public string IdStatus { get; }

    public string CanonicalSha256 { get; }

    public IReadOnlyList<string> Capabilities { get; }

    public IReadOnlyList<CatalogItem> Items { get; }

    public IReadOnlyList<CatalogLocation> Locations { get; }

    public IReadOnlyDictionary<string, long> AddressableItemIds { get; }

    public IReadOnlyDictionary<string, long> AddressableLocationIds { get; }
}

public enum CatalogEntryKind
{
    Addressable,
    Event,
}

public enum CatalogItemClassification
{
    Progression,
    ProgressionSkipBalancing,
    ProgressionUseful,
    Useful,
    Filler,
    Trap,
}

public sealed class CatalogItem
{
    internal CatalogItem(
        CatalogEntryKind kind,
        long? id,
        string apName,
        CatalogItemClassification classification,
        string? capability,
        int? progressiveLevel,
        int? poolCount,
        string? duplicateBehavior,
        string releaseTier)
    {
        Kind = kind;
        Id = id;
        ApName = apName;
        Classification = classification;
        Capability = capability;
        ProgressiveLevel = progressiveLevel;
        PoolCount = poolCount;
        DuplicateBehavior = duplicateBehavior;
        ReleaseTier = releaseTier;
    }

    public CatalogEntryKind Kind { get; }

    public long? Id { get; }

    public string ApName { get; }

    public CatalogItemClassification Classification { get; }

    public string? Capability { get; }

    public int? ProgressiveLevel { get; }

    public int? PoolCount { get; }

    public string? DuplicateBehavior { get; }

    public string ReleaseTier { get; }
}

public sealed class CatalogLocation
{
    internal CatalogLocation(
        CatalogEntryKind kind,
        long? id,
        string apName,
        string category,
        string era,
        string? gameId,
        string detector,
        IEnumerable<string> requiredCapabilities,
        string releaseTier)
    {
        Kind = kind;
        Id = id;
        ApName = apName;
        Category = category;
        Era = era;
        GameId = gameId;
        Detector = detector;
        RequiredCapabilities = new ReadOnlyCollection<string>(
            requiredCapabilities.ToArray());
        ReleaseTier = releaseTier;
    }

    public CatalogEntryKind Kind { get; }

    public long? Id { get; }

    public string ApName { get; }

    public string Category { get; }

    public string Era { get; }

    public string? GameId { get; }

    public string Detector { get; }

    public IReadOnlyList<string> RequiredCapabilities { get; }

    public string ReleaseTier { get; }
}
