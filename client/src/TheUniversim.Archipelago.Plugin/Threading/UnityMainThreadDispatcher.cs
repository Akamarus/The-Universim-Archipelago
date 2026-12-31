using TheUniversim.Archipelago.Core.Threading;
using CoreDispatcher = TheUniversim.Archipelago.Core.Threading.UnityMainThreadDispatcher;

namespace TheUniversim.Archipelago.Plugin.Threading;

internal sealed class UnityMainThreadDispatcher
{
    private readonly CoreDispatcher _dispatcher = new CoreDispatcher();

    internal void Enqueue(WorldEpoch epoch, Action action) =>
        _dispatcher.Enqueue(epoch.Current, action);

    internal int Drain(WorldEpoch epoch) =>
        _dispatcher.Drain(epoch.IsActive ? epoch.Current : long.MinValue);
}
