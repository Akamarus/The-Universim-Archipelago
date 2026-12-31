using TheUniversim.Archipelago.Core.Connection;

namespace TheUniversim.Archipelago.Core.Tests.Connection;

public sealed class SlotDataCompatibilityTests
{
    [Fact]
    public void Accepts_the_exact_catalog_contract_and_supported_client_version()
    {
        var slotData = ValidSlotData();

        SlotDataCompatibilityResult result = SlotDataCompatibility.Validate(
            slotData,
            1,
            "4545E86A8F57BE05D7BD436C76418FAEA156C2BBEC89DC3367A69467F8119706",
            new Version(0, 1, 0));

        Assert.True(result.Compatible);
        Assert.Empty(result.Failures);
    }

    [Fact]
    public void Rejects_missing_or_mismatched_contract_values()
    {
        var slotData = ValidSlotData();
        slotData["catalog_version"] = 2L;
        slotData["catalog_sha256"] = "wrong";
        slotData["client_min_version"] = "0.2.0";
        slotData["compatibility_policy"] = "best_effort";

        SlotDataCompatibilityResult result = SlotDataCompatibility.Validate(
            slotData,
            1,
            "4545e86a8f57be05d7bd436c76418faea156c2bbec89dc3367a69467f8119706",
            new Version(0, 1, 0));

        Assert.False(result.Compatible);
        Assert.Contains(result.Failures, failure => failure.Contains("catalog version", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Failures, failure => failure.Contains("checksum", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Failures, failure => failure.Contains("client", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Failures, failure => failure.Contains("policy", StringComparison.OrdinalIgnoreCase));
    }

    private static Dictionary<string, object> ValidSlotData() => new Dictionary<string, object>
    {
        ["catalog_version"] = 1L,
        ["catalog_sha256"] = "4545e86a8f57be05d7bd436c76418faea156c2bbec89dc3367a69467f8119706",
        ["client_min_version"] = "0.1.0",
        ["compatibility_policy"] = "exact_catalog",
    };
}
