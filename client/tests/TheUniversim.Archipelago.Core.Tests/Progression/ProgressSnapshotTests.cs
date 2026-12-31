using TheUniversim.Archipelago.Core.Catalog;
using TheUniversim.Archipelago.Core.Progression;

namespace TheUniversim.Archipelago.Core.Tests.Progression;

public sealed class ProgressSnapshotTests
{
    [Fact]
    public void Completed_research_maps_to_its_catalog_location()
    {
        ProgressSnapshot snapshot = ProgressSnapshot.FromCompletedResearch(
            CatalogLoader.LoadEmbedded(),
            new[] { "Primitive Tools" });

        Assert.Equal(new[] { "Primitive Tools" }, snapshot.CompletedResearchIds);
        Assert.Equal(new[] { 35_273_001L }, snapshot.CompletedLocationIds);
        Assert.Empty(snapshot.UnknownResearchIds);
    }

    [Fact]
    public void Unknown_research_is_preserved_for_diagnostics_but_not_submitted()
    {
        ProgressSnapshot snapshot = ProgressSnapshot.FromCompletedResearch(
            CatalogLoader.LoadEmbedded(),
            new[] { "Unknown Prototype Research", "Primitive Tools" });

        Assert.Equal(
            new[] { "Primitive Tools", "Unknown Prototype Research" },
            snapshot.CompletedResearchIds);
        Assert.Equal(new[] { 35_273_001L }, snapshot.CompletedLocationIds);
        Assert.Equal(new[] { "Unknown Prototype Research" }, snapshot.UnknownResearchIds);
    }

    [Fact]
    public void Repeated_and_reordered_captures_are_equal_and_deduplicated()
    {
        CatalogDocument catalog = CatalogLoader.LoadEmbedded();
        ProgressSnapshot first = ProgressSnapshot.FromCompletedResearch(
            catalog,
            new[] { "Primitive Tools", "Unmapped", "Primitive Tools" });
        ProgressSnapshot second = ProgressSnapshot.FromCompletedResearch(
            catalog,
            new[] { "Unmapped", "Primitive Tools" });

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.Single(first.CompletedLocationIds);
    }

    [Fact]
    public void Snapshot_does_not_retain_the_mutable_capture_collection()
    {
        var completed = new List<string> { "Primitive Tools" };
        ProgressSnapshot snapshot = ProgressSnapshot.FromCompletedResearch(
            CatalogLoader.LoadEmbedded(),
            completed);

        completed.Clear();

        Assert.Equal(new[] { "Primitive Tools" }, snapshot.CompletedResearchIds);
        Assert.Equal(new[] { 35_273_001L }, snapshot.CompletedLocationIds);
    }
}
