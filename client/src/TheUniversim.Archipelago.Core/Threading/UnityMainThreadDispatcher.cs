using System.Collections.Concurrent;

namespace TheUniversim.Archipelago.Core.Threading;

public sealed class UnityMainThreadDispatcher
{
    private readonly ConcurrentQueue<EpochAction> _pending =
        new ConcurrentQueue<EpochAction>();

    public int PendingCount => _pending.Count;

    public void Enqueue(long epoch, Action action)
    {
        if (action is null)
        {
            throw new ArgumentNullException(nameof(action));
        }

        _pending.Enqueue(new EpochAction(epoch, action));
    }

    public int Drain(long currentEpoch)
    {
        int executed = 0;
        while (_pending.TryDequeue(out EpochAction? pending))
        {
            if (pending.Epoch != currentEpoch)
            {
                continue;
            }

            pending.Action();
            executed++;
        }

        return executed;
    }

    private sealed class EpochAction
    {
        internal EpochAction(long epoch, Action action)
        {
            Epoch = epoch;
            Action = action;
        }

        internal long Epoch { get; }

        internal Action Action { get; }
    }
}
