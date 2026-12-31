using System.Collections.ObjectModel;
using TheUniversim.Archipelago.Core.Catalog;

namespace TheUniversim.Archipelago.Core.Progression;

public interface IGameProgressSource
{
    ProgressSnapshot Capture();
}

public sealed class ProgressSnapshot : IEquatable<ProgressSnapshot>
{
    private ProgressSnapshot(
        IEnumerable<string> completedResearchIds,
        IEnumerable<long> completedLocationIds,
        IEnumerable<string> unknownResearchIds)
    {
        CompletedResearchIds = new ReadOnlyCollection<string>(
            completedResearchIds.ToArray());
        CompletedLocationIds = new ReadOnlyCollection<long>(
            completedLocationIds.ToArray());
        UnknownResearchIds = new ReadOnlyCollection<string>(
            unknownResearchIds.ToArray());
    }

    public IReadOnlyList<string> CompletedResearchIds { get; }

    public IReadOnlyList<long> CompletedLocationIds { get; }

    public IReadOnlyList<string> UnknownResearchIds { get; }

    public static ProgressSnapshot FromCompletedResearch(
        CatalogDocument catalog,
        IEnumerable<string> completedResearchIds)
    {
        if (catalog is null)
        {
            throw new ArgumentNullException(nameof(catalog));
        }

        if (completedResearchIds is null)
        {
            throw new ArgumentNullException(nameof(completedResearchIds));
        }

        string[] completed = completedResearchIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim())
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
        IReadOnlyDictionary<string, long> researchLocations = catalog.Locations
            .Where(location =>
                location.Kind == CatalogEntryKind.Addressable
                && location.Detector == "research_completed"
                && location.GameId is not null)
            .ToDictionary(
                location => location.GameId!,
                location => location.Id!.Value,
                StringComparer.Ordinal);
        long[] locations = completed
            .Where(researchLocations.ContainsKey)
            .Select(id => researchLocations[id])
            .Distinct()
            .OrderBy(id => id)
            .ToArray();
        string[] unknown = completed
            .Where(id => !researchLocations.ContainsKey(id))
            .ToArray();
        return new ProgressSnapshot(completed, locations, unknown);
    }

    public bool Equals(ProgressSnapshot? other) =>
        other is not null
        && CompletedResearchIds.SequenceEqual(
            other.CompletedResearchIds,
            StringComparer.Ordinal)
        && CompletedLocationIds.SequenceEqual(other.CompletedLocationIds)
        && UnknownResearchIds.SequenceEqual(
            other.UnknownResearchIds,
            StringComparer.Ordinal);

    public override bool Equals(object? obj) => Equals(obj as ProgressSnapshot);

    public override int GetHashCode()
    {
        unchecked
        {
            int hash = 17;
            foreach (string researchId in CompletedResearchIds)
            {
                hash = (hash * 31) ^ StringComparer.Ordinal.GetHashCode(researchId);
            }

            foreach (long locationId in CompletedLocationIds)
            {
                hash = (hash * 31) ^ locationId.GetHashCode();
            }

            return hash;
        }
    }
}
