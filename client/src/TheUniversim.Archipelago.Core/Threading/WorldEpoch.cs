namespace TheUniversim.Archipelago.Core.Threading;

public sealed class WorldEpoch
{
    private readonly object _sync = new object();
    private long _current;
    private bool _isActive;

    public long Current
    {
        get
        {
            lock (_sync)
            {
                return _current;
            }
        }
    }

    public bool IsActive
    {
        get
        {
            lock (_sync)
            {
                return _isActive;
            }
        }
    }

    public long BeginWorld()
    {
        lock (_sync)
        {
            _current++;
            _isActive = true;
            return _current;
        }
    }

    public void CancelWorld()
    {
        lock (_sync)
        {
            if (!_isActive)
            {
                return;
            }

            _current++;
            _isActive = false;
        }
    }

    public bool IsCurrent(long epoch)
    {
        lock (_sync)
        {
            return _isActive && _current == epoch;
        }
    }
}
