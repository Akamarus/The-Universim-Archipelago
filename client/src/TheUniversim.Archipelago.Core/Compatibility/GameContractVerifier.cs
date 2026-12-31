using System.Collections.ObjectModel;

namespace TheUniversim.Archipelago.Core.Compatibility;

public sealed class ContractCheckResult
{
    public ContractCheckResult(string name, bool passed, string detail)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
        Passed = passed;
        Detail = detail ?? throw new ArgumentNullException(nameof(detail));
    }

    public string Name { get; }

    public bool Passed { get; }

    public string Detail { get; }
}

public sealed class GameContractVerificationResult
{
    internal GameContractVerificationResult(IEnumerable<string> failures)
    {
        Failures = new ReadOnlyCollection<string>(failures.ToArray());
    }

    public bool IsCompatible => Failures.Count == 0;

    public IReadOnlyList<string> Failures { get; }
}

public static class GameContractVerifier
{
    public static GameContractVerificationResult Verify(
        GameBuildFingerprint actualFingerprint,
        IReadOnlyDictionary<string, string> expectedAssemblySha256,
        IEnumerable<ContractCheckResult> requiredChecks)
    {
        if (actualFingerprint is null)
        {
            throw new ArgumentNullException(nameof(actualFingerprint));
        }

        if (expectedAssemblySha256 is null)
        {
            throw new ArgumentNullException(nameof(expectedAssemblySha256));
        }

        if (requiredChecks is null)
        {
            throw new ArgumentNullException(nameof(requiredChecks));
        }

        var failures = new List<string>();
        foreach (KeyValuePair<string, string> expected in expectedAssemblySha256)
        {
            if (!actualFingerprint.AssemblySha256.TryGetValue(expected.Key, out string? actual))
            {
                failures.Add($"{expected.Key}: required assembly was not fingerprinted");
                continue;
            }

            if (!string.Equals(actual, expected.Value, StringComparison.OrdinalIgnoreCase))
            {
                failures.Add($"{expected.Key}: SHA-256 mismatch");
            }
        }

        failures.AddRange(requiredChecks
            .Where(check => !check.Passed)
            .Select(check => $"{check.Name}: {check.Detail}"));
        return new GameContractVerificationResult(failures);
    }
}

public static class GameIntegrationActivator
{
    public static bool TryActivate(
        GameContractVerificationResult verification,
        Action activation)
    {
        if (verification is null)
        {
            throw new ArgumentNullException(nameof(verification));
        }

        if (activation is null)
        {
            throw new ArgumentNullException(nameof(activation));
        }

        if (!verification.IsCompatible)
        {
            return false;
        }

        activation();
        return true;
    }
}
