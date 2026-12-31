using TheUniversim.Archipelago.Core.Connection;
using TheUniversim.Archipelago.Plugin.Connection;

namespace TheUniversim.Archipelago.Core.Tests.Connection;

public sealed class ReconnectControllerTests
{
    private static readonly ConnectionRequest FirstRequest = new ConnectionRequest(
        "localhost",
        38281,
        "Universim Prototype",
        string.Empty,
        "stable-client-id");

    [Fact]
    public async Task Waiting_state_schedules_exactly_one_reconnect()
    {
        var gateway = new FakeGateway();
        var delay = new ControlledDelay();
        using var controller = new ReconnectController(gateway, delay.WaitAsync);

        await controller.ConnectAsync(FirstRequest, CancellationToken.None);
        gateway.Publish(Waiting(FirstRequest, TimeSpan.FromSeconds(4)));
        gateway.Publish(Waiting(FirstRequest, TimeSpan.FromSeconds(4)));

        Assert.Equal(TimeSpan.FromSeconds(4), await delay.Started.Task.WaitAsync(TimeSpan.FromSeconds(2)));
        Assert.Single(gateway.ConnectRequests);

        delay.Release();
        await gateway.WaitForConnectCountAsync(2);

        Assert.Equal(2, gateway.ConnectRequests.Count);
        Assert.All(gateway.ConnectRequests, request => Assert.Equal(FirstRequest, request));
    }

    [Fact]
    public async Task Changing_endpoint_cancels_the_stale_retry()
    {
        var gateway = new FakeGateway();
        var delay = new ControlledDelay();
        using var controller = new ReconnectController(gateway, delay.WaitAsync);

        await controller.ConnectAsync(FirstRequest, CancellationToken.None);
        gateway.Publish(Waiting(FirstRequest, TimeSpan.FromSeconds(30)));
        await delay.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));

        var changedRequest = new ConnectionRequest(
            "127.0.0.1",
            49100,
            "Changed Slot",
            string.Empty,
            "stable-client-id");
        await controller.ConnectAsync(changedRequest, CancellationToken.None);
        delay.Release();
        await Task.Delay(50);

        Assert.Equal(new[] { FirstRequest, changedRequest }, gateway.ConnectRequests);
        Assert.True(delay.WasCancelled);
    }

    [Fact]
    public async Task Authentication_failure_does_not_retry()
    {
        var gateway = new FakeGateway();
        var delay = new ControlledDelay();
        using var controller = new ReconnectController(gateway, delay.WaitAsync);

        await controller.ConnectAsync(FirstRequest, CancellationToken.None);
        var machine = new ConnectionStateMachine(ReconnectBackoff.Default);
        ConnectionAttempt attempt = Assert.IsType<ConnectionAttempt>(
            machine.BeginConnect(FirstRequest));
        machine.MarkAuthenticationFailure(attempt, "InvalidSlot");
        gateway.Publish(machine.Current);

        await Task.Delay(50);

        Assert.False(delay.Started.Task.IsCompleted);
        Assert.Single(gateway.ConnectRequests);
    }

    [Fact]
    public async Task Manual_disconnect_cancels_retry_and_unsubscribes_on_dispose()
    {
        var gateway = new FakeGateway();
        var delay = new ControlledDelay();
        var controller = new ReconnectController(gateway, delay.WaitAsync);

        await controller.ConnectAsync(FirstRequest, CancellationToken.None);
        gateway.Publish(Waiting(FirstRequest, TimeSpan.FromSeconds(3)));
        await delay.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));

        await controller.DisconnectAsync(CancellationToken.None);
        controller.Dispose();
        gateway.Publish(Waiting(FirstRequest, TimeSpan.FromSeconds(3)));
        delay.Release();
        await Task.Delay(50);

        Assert.Equal(1, gateway.DisconnectCount);
        Assert.Single(gateway.ConnectRequests);
        Assert.True(delay.WasCancelled);
    }

    private static ConnectionState Waiting(ConnectionRequest request, TimeSpan delay) =>
        CreateWaiting(request, delay);

    private static ConnectionState CreateWaiting(
        ConnectionRequest request,
        TimeSpan expectedDelay)
    {
        var machine = new ConnectionStateMachine(
            new ReconnectBackoff(expectedDelay, expectedDelay));
        ConnectionAttempt attempt = Assert.IsType<ConnectionAttempt>(
            machine.BeginConnect(request));
        machine.MarkConnectionFailure(attempt, "SocketClosed");
        return machine.Current;
    }

    private sealed class ControlledDelay
    {
        private readonly TaskCompletionSource<bool> _release =
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource<TimeSpan> Started { get; } =
            new TaskCompletionSource<TimeSpan>(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool WasCancelled { get; private set; }

        public async Task WaitAsync(TimeSpan delay, CancellationToken cancellationToken)
        {
            Started.TrySetResult(delay);
            try
            {
                await _release.Task.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                WasCancelled = true;
                throw;
            }
        }

        public void Release() => _release.TrySetResult(true);
    }

    private sealed class FakeGateway : IArchipelagoGateway
    {
        private readonly TaskCompletionSource<bool> _secondConnect =
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        public event Action<ReceivedItemsSnapshot>? InventoryChanged
        {
            add { }
            remove { }
        }

        public event Action<IReadOnlyCollection<long>>? CheckedLocationsChanged
        {
            add { }
            remove { }
        }

        public event Action<ConnectionState>? StateChanged;

        public List<ConnectionRequest> ConnectRequests { get; } = new List<ConnectionRequest>();

        public int DisconnectCount { get; private set; }

        public Task<LoginSnapshot> ConnectAsync(
            ConnectionRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ConnectRequests.Add(request);
            if (ConnectRequests.Count >= 2)
            {
                _secondConnect.TrySetResult(true);
            }

            return Task.FromResult(new LoginSnapshot(
                Array.Empty<long>(),
                ReceivedItemsSnapshot.Empty,
                new Dictionary<string, object>(),
                new ServerSlotIdentity("test-seed", 0, 1)));
        }

        public Task DisconnectAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DisconnectCount++;
            return Task.CompletedTask;
        }

        public Task SubmitLocationsAsync(
            IReadOnlyCollection<long> locationIds,
            CancellationToken cancellationToken) => Task.CompletedTask;

        public Task SetGoalCompletedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public void Publish(ConnectionState state) => StateChanged?.Invoke(state);

        public Task WaitForConnectCountAsync(int count) => count <= 1
            ? Task.CompletedTask
            : _secondConnect.Task.WaitAsync(TimeSpan.FromSeconds(2));
    }
}
