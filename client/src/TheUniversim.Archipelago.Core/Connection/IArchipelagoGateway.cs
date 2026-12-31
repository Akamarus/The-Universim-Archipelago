namespace TheUniversim.Archipelago.Core.Connection;

public interface IArchipelagoGateway
{
    event Action<ReceivedItemsSnapshot>? InventoryChanged;

    event Action<IReadOnlyCollection<long>>? CheckedLocationsChanged;

    event Action<ConnectionState>? StateChanged;

    Task<LoginSnapshot> ConnectAsync(
        ConnectionRequest request,
        CancellationToken cancellationToken);

    Task DisconnectAsync(CancellationToken cancellationToken);

    Task SubmitLocationsAsync(
        IReadOnlyCollection<long> locationIds,
        CancellationToken cancellationToken);

    Task SetGoalCompletedAsync(CancellationToken cancellationToken);
}
