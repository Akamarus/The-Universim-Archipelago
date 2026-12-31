namespace TheUniversim.Archipelago.Core.Progression;

/// <summary>One budget per connected town, across all eligible batteries.</summary>
public sealed class EnergyBudget
{
    public const long JoulesPerUnit = 1_000_000;
    public const int Limit = 100;
    public const double Interval = 10;
    private double _next;
    public long Credit { get; private set; }

    // Positive means donate. Round inward to keep the reserve intact.
    public static int Plan(long charge, long capacity)
    {
        if (capacity <= 0 || charge < 0 || charge > capacity) return 0;
        long surplus = charge - (capacity - capacity / 5);
        if (surplus > 0) return (int)Math.Min(Limit, surplus);
        long shortage = capacity / 5 - charge;
        return -(int)Math.Min(Limit, Math.Max(0, shortage));
    }

    public bool Begin(double now)
    {
        if (now < _next) return false;
        _next = now + Interval;
        return true;
    }

    public long Request(int missing) => Math.Max(0, Math.Min(Limit, Math.Max(0, missing)) * JoulesPerUnit - Credit);

    public void Received(long requested, long granted)
    {
        if (granted < 0 || granted > requested || requested > Limit * JoulesPerUnit - Credit)
            throw new ArgumentOutOfRangeException(nameof(granted));
        Credit += granted;
    }

    // Keep fractional joules and charge that no longer fits until a later tick.
    public int Available(int missing) => (int)Math.Min(Credit / JoulesPerUnit, Math.Max(0, missing));
    public void Applied(int actual)
    {
        if (actual < 0 || actual > Credit / JoulesPerUnit) throw new ArgumentOutOfRangeException(nameof(actual));
        Credit -= actual * JoulesPerUnit;
    }
}
