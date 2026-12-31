using System.Collections.ObjectModel;
using System.Globalization;
using Newtonsoft.Json.Linq;

namespace TheUniversim.Archipelago.Core.Connection;

public sealed class SlotDataCompatibilityResult
{
    internal SlotDataCompatibilityResult(IEnumerable<string> failures)
    {
        Failures = new ReadOnlyCollection<string>(failures.ToArray());
    }

    public bool Compatible => Failures.Count == 0;

    public IReadOnlyList<string> Failures { get; }
}

public static class SlotDataCompatibility
{
    // The plugin metadata and the separate connection helper must agree.
    public const string ClientVersion = "0.5.3";

    public static SlotDataCompatibilityResult Validate(
        IReadOnlyDictionary<string, object> slotData,
        int expectedCatalogVersion,
        string expectedCatalogSha256,
        Version clientVersion)
    {
        if (slotData is null)
        {
            throw new ArgumentNullException(nameof(slotData));
        }

        if (string.IsNullOrWhiteSpace(expectedCatalogSha256))
        {
            throw new ArgumentException("Expected checksum must not be empty.", nameof(expectedCatalogSha256));
        }

        if (clientVersion is null)
        {
            throw new ArgumentNullException(nameof(clientVersion));
        }

        var failures = new List<string>();
        if (!TryReadInteger(slotData, "catalog_version", out int catalogVersion)
            || catalogVersion != expectedCatalogVersion)
        {
            failures.Add($"Slot-data catalog version must be {expectedCatalogVersion}.");
        }

        if (!TryReadString(slotData, "catalog_sha256", out string? checksum)
            || !string.Equals(
                checksum,
                expectedCatalogSha256,
                StringComparison.OrdinalIgnoreCase))
        {
            failures.Add("Slot-data catalog checksum does not match this client.");
        }

        if (!TryReadString(slotData, "compatibility_policy", out string? policy)
            || !string.Equals(policy, "exact_catalog", StringComparison.Ordinal))
        {
            failures.Add("Slot-data compatibility policy must be exact_catalog.");
        }

        if (!TryReadString(slotData, "client_min_version", out string? minimumText)
            || !Version.TryParse(minimumText, out Version? minimumVersion))
        {
            failures.Add("Slot-data client minimum version is missing or invalid.");
        }
        else if (minimumVersion > clientVersion)
        {
            failures.Add(
                $"Seed requires client {minimumVersion} or newer; this client is {clientVersion}.");
        }

        return new SlotDataCompatibilityResult(failures);
    }

    private static bool TryReadInteger(
        IReadOnlyDictionary<string, object> data,
        string key,
        out int value)
    {
        value = default;
        if (!data.TryGetValue(key, out object? raw))
        {
            return false;
        }

        raw = Unwrap(raw);
        try
        {
            value = Convert.ToInt32(raw, CultureInfo.InvariantCulture);
            return true;
        }
        catch (Exception exception) when (
            exception is FormatException
            || exception is InvalidCastException
            || exception is OverflowException)
        {
            return false;
        }
    }

    private static bool TryReadString(
        IReadOnlyDictionary<string, object> data,
        string key,
        out string? value)
    {
        value = null;
        if (!data.TryGetValue(key, out object? raw))
        {
            return false;
        }

        value = Unwrap(raw) as string;
        return !string.IsNullOrWhiteSpace(value);
    }

    private static object? Unwrap(object? value) =>
        value is JValue jsonValue
            ? jsonValue.Value
            : value;
}
