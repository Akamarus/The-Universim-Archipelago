using TheUniversim.Archipelago.Core.Catalog;
using TheUniversim.Archipelago.Core.Connection;
using TheUniversim.Archipelago.Core.Progression;

namespace TheUniversim.Archipelago.Core.Tests.Progression;

public sealed class CapabilityTests
{
    private const long RecreationKnowledge = 35_272_001L;

    [Fact]
    public void Empty_inventory_has_no_recreation_capability()
    {
        CapabilitySet capabilities = CapabilitySet.FromInventory(
            CatalogLoader.LoadEmbedded(),
            new InventorySnapshot(Array.Empty<ReceivedItem>()));

        Assert.False(capabilities.Contains("research.recreation"));
        Assert.Equal(0, capabilities.Level("research.recreation"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(10)]
    public void One_or_more_copies_grant_exactly_level_one(int copies)
    {
        ReceivedItem[] items = Enumerable.Range(0, copies)
            .Select(_ => new ReceivedItem(RecreationKnowledge, 35_273_001L, 1))
            .ToArray();

        CapabilitySet capabilities = CapabilitySet.FromInventory(
            CatalogLoader.LoadEmbedded(),
            new InventorySnapshot(items));

        Assert.True(capabilities.Contains("research.recreation"));
        Assert.Equal(1, capabilities.Level("research.recreation"));
    }

    [Fact]
    public void Complete_ordered_inventory_rebuild_is_deterministic_and_ignores_unknown_items()
    {
        var firstInventory = new InventorySnapshot(new[]
        {
            new ReceivedItem(99_999_999L, 0, 2),
            new ReceivedItem(RecreationKnowledge, 35_273_001L, 1),
            new ReceivedItem(RecreationKnowledge, 35_273_001L, 1),
        });
        var secondInventory = new InventorySnapshot(firstInventory.Items);

        CapabilitySet first = CapabilitySet.FromInventory(
            CatalogLoader.LoadEmbedded(),
            firstInventory);
        CapabilitySet second = CapabilitySet.FromInventory(
            CatalogLoader.LoadEmbedded(),
            secondInventory);

        Assert.Equal(firstInventory, secondInventory);
        Assert.Equal(first, second);
        Assert.Equal(new[] { 99_999_999L }, first.UnknownItemIds);
    }

    [Fact]
    public void Recreation_gate_preserves_vanilla_denials_and_other_research()
    {
        CapabilitySet none = CapabilitySet.Empty;
        CapabilitySet recreation = CapabilitySet.FromInventory(
            CatalogLoader.LoadEmbedded(),
            new InventorySnapshot(new[]
            {
                new ReceivedItem(RecreationKnowledge, 35_273_001L, 1),
            }));

        Assert.False(ResearchCapabilityPolicy.ApplyEligibility(
            "Recreation", vanillaEnabled: false, recreation, archipelagoWorldActive: true));
        Assert.False(ResearchCapabilityPolicy.ApplyEligibility(
            "Recreation", vanillaEnabled: true, none, archipelagoWorldActive: true));
        Assert.True(ResearchCapabilityPolicy.ApplyEligibility(
            "Recreation", vanillaEnabled: true, recreation, archipelagoWorldActive: true));
        Assert.True(ResearchCapabilityPolicy.ApplyEligibility(
            "Primitive Tools", vanillaEnabled: true, none, archipelagoWorldActive: true));
        Assert.False(ResearchCapabilityPolicy.ApplyEligibility(
            "Primitive Tools", vanillaEnabled: false, recreation, archipelagoWorldActive: true));
    }

    [Fact]
    public void Inactive_archipelago_world_never_changes_vanilla_eligibility_or_queueing()
    {
        Assert.True(ResearchCapabilityPolicy.ApplyEligibility(
            "Recreation",
            vanillaEnabled: true,
            CapabilitySet.Empty,
            archipelagoWorldActive: false));
        Assert.False(ResearchCapabilityPolicy.ApplyEligibility(
            "Recreation",
            vanillaEnabled: false,
            CapabilitySet.Empty,
            archipelagoWorldActive: false));
        Assert.True(ResearchCapabilityPolicy.CanQueue(
            "Recreation",
            CapabilitySet.Empty,
            archipelagoWorldActive: false));
        Assert.False(ResearchCapabilityPolicy.CanQueue(
            "Recreation",
            CapabilitySet.Empty,
            archipelagoWorldActive: true));
    }
}
