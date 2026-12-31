using System.Collections.ObjectModel;
using TheUniversim.Archipelago.Core.Progression;

namespace TheUniversim.Archipelago.Core.Reconciliation;

public sealed class SlotSettings : IEquatable<SlotSettings>
{
    public static SlotSettings Prototype { get; } = new SlotSettings(
        "prototype",
        "prototype_complete");

    public SlotSettings(string releaseTier, string goal)
    {
        ReleaseTier = string.IsNullOrWhiteSpace(releaseTier)
            ? throw new ArgumentException("Release tier must not be empty.", nameof(releaseTier))
            : releaseTier;
        Goal = string.IsNullOrWhiteSpace(goal)
            ? throw new ArgumentException("Goal must not be empty.", nameof(goal))
            : goal;
    }

    public string ReleaseTier { get; }

    public string Goal { get; }

    public bool Equals(SlotSettings? other) =>
        other is not null
        && ReleaseTier == other.ReleaseTier
        && Goal == other.Goal;

    public override bool Equals(object? obj) => Equals(obj as SlotSettings);

    public override int GetHashCode() =>
        (StringComparer.Ordinal.GetHashCode(ReleaseTier) * 397)
        ^ StringComparer.Ordinal.GetHashCode(Goal);
}

public sealed class ReconciliationPlan : IEquatable<ReconciliationPlan>
{
    public ReconciliationPlan(
        IEnumerable<long> missingServerChecks,
        CapabilitySet desiredCapabilities,
        bool goalCompleted)
    {
        MissingServerChecks = new ReadOnlyCollection<long>(
            (missingServerChecks ?? throw new ArgumentNullException(nameof(missingServerChecks)))
            .Distinct()
            .OrderBy(id => id)
            .ToArray());
        DesiredCapabilities = desiredCapabilities
            ?? throw new ArgumentNullException(nameof(desiredCapabilities));
        GoalCompleted = goalCompleted;
    }

    public IReadOnlyList<long> MissingServerChecks { get; }

    public CapabilitySet DesiredCapabilities { get; }

    public bool GoalCompleted { get; }

    public bool Equals(ReconciliationPlan? other) =>
        other is not null
        && GoalCompleted == other.GoalCompleted
        && MissingServerChecks.SequenceEqual(other.MissingServerChecks)
        && DesiredCapabilities.Equals(other.DesiredCapabilities);

    public override bool Equals(object? obj) => Equals(obj as ReconciliationPlan);

    public override int GetHashCode()
    {
        unchecked
        {
            int hash = DesiredCapabilities.GetHashCode();
            hash = (hash * 397) ^ GoalCompleted.GetHashCode();
            foreach (long check in MissingServerChecks)
            {
                hash = (hash * 397) ^ check.GetHashCode();
            }

            return hash;
        }
    }
}
