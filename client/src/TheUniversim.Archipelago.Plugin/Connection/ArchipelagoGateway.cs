using System.Collections.ObjectModel;
using System.Net.Sockets;
using System.Net.WebSockets;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.Exceptions;
using Archipelago.MultiClient.Net.Helpers;
using Archipelago.MultiClient.Net.Models;
using Archipelago.MultiClient.Net.Packets;
using TheUniversim.Archipelago.Core.Catalog;
using TheUniversim.Archipelago.Core.Connection;
using CoreReceivedItem = TheUniversim.Archipelago.Core.Connection.ReceivedItem;

namespace TheUniversim.Archipelago.Plugin.Connection;

public sealed class ArchipelagoGateway : IArchipelagoGateway, IDisposable
{
    private const string GameName = "The Universim";
    private static readonly Version ProtocolVersion = new Version(0, 6, 7);

    private readonly object _sync = new object();
    private readonly SemaphoreSlim _connectionGate = new SemaphoreSlim(1, 1);
    private readonly ConnectionStateMachine _stateMachine =
        new ConnectionStateMachine(ReconnectBackoff.Default);
    private ReceivedItemAccumulator _inventory = new ReceivedItemAccumulator();
    private readonly HashSet<long> _checkedLocations = new HashSet<long>();
    private readonly Version _clientVersion;
    public string? ExpectedSeed { get; set; }
    private ServerSlotIdentity? _boundSlot;
    private readonly Action<string> _info;
    private readonly Action<string> _warning;
    private ArchipelagoSession? _session;
    private SessionSubscription? _subscription;
    private bool _disposed;

    public ArchipelagoGateway(
        Version clientVersion,
        Action<string>? info = null,
        Action<string>? warning = null)
    {
        _clientVersion = clientVersion ?? throw new ArgumentNullException(nameof(clientVersion));
        _info = info ?? (_ => { });
        _warning = warning ?? (_ => { });
    }

    public event Action<ReceivedItemsSnapshot>? InventoryChanged;

    public event Action<IReadOnlyCollection<long>>? CheckedLocationsChanged;

    public event Action<ConnectionState>? StateChanged;

    public async Task<LoginSnapshot> ConnectAsync(
        ConnectionRequest request,
        CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        if (!ConnectionEndpoint.CanTransmitPassword(request))
        {
            throw new InsecurePasswordException();
        }

        await _connectionGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        ConnectionAttempt? attempt = null;
        ArchipelagoSession? session = null;
        try
        {
            lock (_sync)
            {
                if (_stateMachine.Current.Phase == ConnectionPhase.Authenticated
                    && request.Equals(_stateMachine.Current.Request)
                    && _stateMachine.Current.Login is not null)
                {
                    return _stateMachine.Current.Login;
                }

                attempt = _stateMachine.BeginConnect(request);
                if (attempt is null)
                {
                    throw new InvalidOperationException("A connection attempt is already running.");
                }

                _inventory = new ReceivedItemAccumulator();
            }

            PublishState();
            await ReplaceSessionAsync(null, cancellationToken).ConfigureAwait(false);

            session = ArchipelagoSessionFactory.CreateSession(ConnectionEndpoint.BuildUri(request));
            var subscription = new SessionSubscription(
                session,
                attempt.SessionEpoch,
                OnPacketReceived,
                OnSocketClosed,
                OnSocketError);
            lock (_sync)
            {
                _session = session;
                _subscription = subscription;
            }

            subscription.Attach();

            _info($"Connecting {request}.");
            await AwaitWithCancellation(session.ConnectAsync(), cancellationToken).ConfigureAwait(false);
            LoginResult result = await AwaitWithCancellation(
                session.LoginAsync(
                    GameName,
                    request.Slot,
                    ItemsHandlingFlags.AllItems,
                    ProtocolVersion,
                    tags: Array.Empty<string>(),
                    uuid: request.ClientId,
                    password: request.Password,
                    requestSlotData: true),
                cancellationToken).ConfigureAwait(false);

            if (result is not LoginSuccessful successful)
            {
                var failure = (LoginFailure)result;
                string codes = failure.ErrorCodes.Length == 0
                    ? "ConnectionRefused"
                    : string.Join(",", failure.ErrorCodes.Select(code => code.ToString()));
                MarkAuthenticationFailed(attempt, codes);
                throw new ArchipelagoAuthenticationException(
                    $"Archipelago login rejected ({codes}).");
            }

            if (!string.Equals(
                    session.ConnectionInfo.Game,
                    GameName,
                    StringComparison.Ordinal))
            {
                MarkAuthenticationFailed(attempt, "IncompatibleGame");
                throw new ArchipelagoCompatibilityException(
                    "The connected slot is not for The Universim.");
            }

            bool rocket = successful.SlotData.TryGetValue("rocket_goal", out var flag) && flag?.ToString()=="1";
            if ((flag != null && !rocket && flag.ToString()!="0") ||
                (successful.SlotData.TryGetValue("goal", out var goal) &&
                 goal?.ToString()!=(rocket ? "launch_rocket" : "generate_electricity")) ||
                (rocket && !successful.SlotData.ContainsKey("goal")))
            {
                MarkAuthenticationFailed(attempt, "IncompatibleSlotData");
                throw new ArchipelagoCompatibilityException("Invalid victory setting.");
            }
            SlotDataCompatibilityResult compatibility = SlotDataCompatibility.Validate(
                successful.SlotData,
                expectedCatalogVersion: 1,
                TheUniversim.Archipelago.Core.Progression.SyncRules.Load(rocket).CanonicalSha256,
                _clientVersion);
            if (!compatibility.Compatible)
            {
                string message = string.Join("; ", compatibility.Failures);
                MarkAuthenticationFailed(attempt, "IncompatibleSlotData");
                throw new ArchipelagoCompatibilityException(message);
            }


            var identity = new ServerSlotIdentity(session.RoomState.Seed,
                session.ConnectionInfo.Team, session.ConnectionInfo.Slot);
            if ((ExpectedSeed != null && ExpectedSeed != identity.SeedName)
                || (ExpectedSeed != null && _boundSlot != null && !_boundSlot.Equals(identity)))
            {
                MarkAuthenticationFailed(attempt, "DifferentSeedOrSlot");
                throw new ArchipelagoCompatibilityException("Unexpected seed, team or slot.");
            }
            _boundSlot = identity;
            // AP omits ReceivedItems entirely for a fresh slot. Late deliveries
            // still pass through OnPacketReceived after this brief grace period.
            await Task.WhenAny(subscription.InitialItemsReceived,
                Task.Delay(250, cancellationToken)).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            LoginSnapshot snapshot;
            lock (_sync)
            {
                _checkedLocations.Clear();
                _checkedLocations.UnionWith(session.Locations.AllLocationsChecked);
                snapshot = new LoginSnapshot(
                    _checkedLocations,
                    _inventory.Snapshot,
                    new ReadOnlyDictionary<string, object>(successful.SlotData),
                    new ServerSlotIdentity(
                        session.RoomState.Seed,
                        session.ConnectionInfo.Team,
                        session.ConnectionInfo.Slot));
                if (!_stateMachine.MarkAuthenticated(attempt, snapshot))
                {
                    throw new OperationCanceledException("Connection attempt became stale.");
                }
            }

            PublishState();
            InventoryChanged?.Invoke(snapshot.Inventory);
            CheckedLocationsChanged?.Invoke(snapshot.CheckedLocations);
            _info($"Authenticated {request} with compatible slot data.");
            return snapshot;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            if (attempt is not null)
            {
                lock (_sync)
                {
                    _stateMachine.CancelAttempt(attempt);
                }

                PublishState();
            }

            if (session is not null)
            {
                await ReplaceSessionAsync(session, CancellationToken.None).ConfigureAwait(false);
            }

            throw;
        }
        catch (ArchipelagoGatewayException)
        {
            if (session is not null)
            {
                await ReplaceSessionAsync(session, CancellationToken.None).ConfigureAwait(false);
            }

            throw;
        }
        catch (Exception exception)
        {
            if (attempt is not null)
            {
                lock (_sync)
                {
                    _stateMachine.MarkConnectionFailure(
                        attempt,
                        exception.GetType().Name);
                }

                PublishState();
            }

            if (session is not null)
            {
                await ReplaceSessionAsync(session, CancellationToken.None).ConfigureAwait(false);
            }

            throw new ArchipelagoGatewayException(
                "Archipelago connection failed.",
                exception);
        }
        finally
        {
            _connectionGate.Release();
        }
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        await _connectionGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ArchipelagoSession? session;
            lock (_sync)
            {
                session = _session;
                _stateMachine.ManualDisconnect();
            }

            PublishState();
            await ReplaceSessionAsync(session, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _connectionGate.Release();
        }
    }

    public Task SubmitLocationsAsync(
        IReadOnlyCollection<long> locationIds,
        CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        cancellationToken.ThrowIfCancellationRequested();
        ArchipelagoSession session = RequireAuthenticatedSession();
        long[] ids = locationIds
            .Distinct()
            .OrderBy(id => id)
            .ToArray();
        session.Locations.CompleteLocationChecks(ids);
        return Task.CompletedTask;
    }

    public async Task SetGoalCompletedAsync(CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        cancellationToken.ThrowIfCancellationRequested();
        ArchipelagoSession session = RequireAuthenticatedSession();
        await AwaitWithCancellation(
            session.Socket.SendPacketAsync(
                new StatusUpdatePacket { Status = ArchipelagoClientState.ClientGoal }),
            cancellationToken).ConfigureAwait(false);
    }

    // Positive joules donate. A withdrawal only credits the actual server-side delta.
    public async Task<long> ExchangeEnergyAsync(long epoch, long joules, CancellationToken token)
    {
        if (joules == 0 || joules < -100_000_000 || joules > 100_000_000)
            throw new ArgumentOutOfRangeException(nameof(joules));
        ArchipelagoSession session;
        lock (_sync)
        {
            session = RequireAuthenticatedSession();
            var login = _stateMachine.Current.Login;
            if (login == null || (login.SlotData.TryGetValue("energy_link", out var setting)
                                   && setting?.ToString() != "1"))
                throw new InvalidOperationException("EnergyLink disabled for this slot.");
            if (_stateMachine.Current.SessionEpoch != epoch) throw new InvalidOperationException();
        }
        string key = "EnergyLink" + session.ConnectionInfo.Team;
        string nonce = Guid.NewGuid().ToString("N");
        var reply = new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Receive(ArchipelagoPacketBase packet)
        {
            if (packet is not SetReplyPacket result || result.Key != key) return;
            // MultiClient ships a different JToken assembly identity. Use the wire
            // names here so Unity and the helper can both keep Newtonsoft 13.
            var data = Newtonsoft.Json.Linq.JObject.FromObject(result);
            if (data["universim_request"]?.ToString() != nonce) return;
            if (!long.TryParse(data["original_value"]?.ToString(), out long before) || before < 0 ||
                !long.TryParse(data["value"]?.ToString(), out long after) || after < 0 ||
                after - before != Math.Max(-before, joules))
                reply.TrySetException(new InvalidDataException("Unexpected EnergyLink balance."));
            else reply.TrySetResult(after - before);
        }
        var operations = new List<object> { new { operation = "add", value = joules } };
        if (joules < 0) operations.Add(new { operation = "max", value = 0 });
        var request = Newtonsoft.Json.Linq.JObject.FromObject(new {
            key, @default = 0, want_reply = true, universim_request = nonce, operations
        }).ToObject<SetPacket>()!;
        session.Socket.PacketReceived += Receive;
        try
        {
            token.ThrowIfCancellationRequested();
            await AwaitWithCancellation(session.Socket.SendPacketAsync(request), token).ConfigureAwait(false);
            return await AwaitWithCancellation(reply.Task, token).ConfigureAwait(false);
        }
        finally { session.Socket.PacketReceived -= Receive; }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        ArchipelagoSession? session;
        SessionSubscription? subscription;
        lock (_sync)
        {
            session = _session;
            subscription = _subscription;
            _session = null;
            _subscription = null;
            _stateMachine.ManualDisconnect();
        }

        if (session is not null)
        {
            subscription?.Detach();
            try
            {
                session.Socket.DisconnectAsync().GetAwaiter().GetResult();
            }
            catch (Exception exception)
            {
                _warning($"Disconnect during disposal failed ({exception.GetType().Name}).");
            }
        }

        _connectionGate.Dispose();
    }

    private async Task ReplaceSessionAsync(
        ArchipelagoSession? expected,
        CancellationToken cancellationToken)
    {
        ArchipelagoSession? session;
        SessionSubscription? subscription = null;
        lock (_sync)
        {
            session = _session;
            if (expected is not null && !ReferenceEquals(expected, session))
            {
                session = expected;
            }

            if (ReferenceEquals(_session, session))
            {
                _session = null;
                subscription = _subscription;
                _subscription = null;
            }
        }

        if (session is null)
        {
            return;
        }

        subscription?.Detach();
        if (session.Socket.Connected)
        {
            try
            {
                await AwaitWithCancellation(
                    session.Socket.DisconnectAsync(),
                    cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                _warning($"Archipelago socket closed during replacement ({exception.GetType().Name}).");
            }
        }
    }

    public event Action<long,string,string>? SentToPlayer;

    public string PlayerName(int slot)
    {
        if (slot<=0) return "Server";
        try { return _session?.Players.GetPlayerAlias(slot) ?? $"Player {slot}"; }
        catch (KeyNotFoundException) { return $"Player {slot}"; }
    }

    private void OnPacketReceived(
        ArchipelagoSession source,
        long epoch,
        ArchipelagoPacketBase packet)
    {
        // The library also raises CheckedLocationsUpdated on local submission.
        // Only a server RoomUpdate (or login snapshot) confirms the check.
        if (packet is RoomUpdatePacket update && update.CheckedLocations?.Length > 0)
            OnCheckedLocationsUpdated(source,epoch,Array.AsReadOnly(update.CheckedLocations));
        if (packet is ItemPrintJsonPacket send && send.Item.Player==source.ConnectionInfo.Slot
            && send.ReceivingPlayer!=source.ConnectionInfo.Slot)
        {
            lock (_sync)
            {
                if (!ReferenceEquals(_session,source) || _stateMachine.Current.SessionEpoch!=epoch
                    || _stateMachine.Current.Phase!=ConnectionPhase.Authenticated) return;
            }
            string item="an item";
            try
            {
                string? game=source.Players.GetPlayerInfo(send.ReceivingPlayer)?.Game;
                if (game!=null) item=source.Items.GetItemName(send.Item.Item,game) ?? item;
            }
            catch (KeyNotFoundException) { }
            SentToPlayer?.Invoke(send.Item.Location,item,PlayerName(send.ReceivingPlayer));
        }

        if (packet is not ReceivedItemsPacket received)
        {
            return;
        }

        ReceivedItemsApplyResult result;
        ArchipelagoSession? session;
        bool authenticated;
        lock (_sync)
        {
            session = _session;
            if (!ReferenceEquals(session, source)
                || _stateMachine.Current.SessionEpoch != epoch)
            {
                return;
            }

            result = _inventory.Apply(
                new ReceivedItemsBatch(
                    received.Index,
                    received.Items.Select(item =>
                        new CoreReceivedItem(item.Item, item.Location, item.Player))));
            authenticated = _stateMachine.Current.Phase == ConnectionPhase.Authenticated;
        }

        if (result.SyncRequired)
        {
            _warning("Received item index gap; requesting a full synchronization.");
            session.Socket.SendPacket(new SyncPacket());
            session.Locations.CompleteLocationChecks();
            return;
        }

        if (authenticated && result.Changed)
        {
            InventoryChanged?.Invoke(result.Snapshot);
        }
    }

    private void OnCheckedLocationsUpdated(
        ArchipelagoSession source,
        long epoch,
        ReadOnlyCollection<long> checkedLocations)
    {
        IReadOnlyCollection<long>? snapshot = null;
        lock (_sync)
        {
            if (!ReferenceEquals(_session, source)
                || _stateMachine.Current.SessionEpoch != epoch)
            {
                return;
            }

            _checkedLocations.UnionWith(checkedLocations);
            if (_stateMachine.Current.Phase == ConnectionPhase.Authenticated)
            {
                snapshot = _checkedLocations.OrderBy(id => id).ToArray();
            }
        }

        if (snapshot is not null)
        {
            CheckedLocationsChanged?.Invoke(snapshot);
        }
    }

    private void OnSocketClosed(
        ArchipelagoSession source,
        long epoch,
        string reason)
    {
        bool changed;
        lock (_sync)
        {
            changed = ReferenceEquals(_session, source)
                && _stateMachine.MarkSocketLost(epoch, "SocketClosed");
        }

        if (changed)
        {
            PublishState();
        }
    }

    private void OnSocketError(
        ArchipelagoSession source,
        long epoch,
        Exception exception,
        string message)
    {
        bool connectionLost;
        lock (_sync)
        {
            if (!ReferenceEquals(_session, source)
                || _stateMachine.Current.SessionEpoch != epoch)
            {
                return;
            }

            connectionLost = IsTransportFailure(exception)
                && _stateMachine.MarkSocketLost(epoch, "SocketError");
        }

        _warning($"Archipelago socket error ({exception.GetType().Name}).");
        if (connectionLost)
        {
            PublishState();
        }
    }

    private static bool IsTransportFailure(Exception exception) =>
        exception is WebSocketException
        || exception is SocketException
        || exception is IOException
        || exception is ObjectDisposedException
        || exception is ArchipelagoSocketClosedException;

    private void MarkAuthenticationFailed(ConnectionAttempt attempt, string code)
    {
        lock (_sync)
        {
            _stateMachine.MarkAuthenticationFailure(attempt, code);
        }

        PublishState();
    }

    private ArchipelagoSession RequireAuthenticatedSession()
    {
        lock (_sync)
        {
            if (_stateMachine.Current.Phase != ConnectionPhase.Authenticated
                || _session is null)
            {
                throw new InvalidOperationException("Archipelago is not authenticated.");
            }

            return _session;
        }
    }

    private void PublishState()
    {
        ConnectionState snapshot;
        lock (_sync)
        {
            snapshot = _stateMachine.Current;
        }

        StateChanged?.Invoke(snapshot);
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(ArchipelagoGateway));
        }
    }

    private static async Task<T> AwaitWithCancellation<T>(
        Task<T> task,
        CancellationToken cancellationToken)
    {
        if (!cancellationToken.CanBeCanceled)
        {
            return await task.ConfigureAwait(false);
        }

        var cancellation = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using (cancellationToken.Register(() => cancellation.TrySetResult(true)))
        {
            Task completed = await Task.WhenAny(task, cancellation.Task)
                .ConfigureAwait(false);
            if (!ReferenceEquals(completed, task))
            {
                throw new OperationCanceledException(cancellationToken);
            }

            return await task.ConfigureAwait(false);
        }
    }

    private static async Task AwaitWithCancellation(
        Task task,
        CancellationToken cancellationToken)
    {
        if (!cancellationToken.CanBeCanceled)
        {
            await task.ConfigureAwait(false);
            return;
        }

        var cancellation = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using (cancellationToken.Register(() => cancellation.TrySetResult(true)))
        {
            Task completed = await Task.WhenAny(task, cancellation.Task)
                .ConfigureAwait(false);
            if (!ReferenceEquals(completed, task))
            {
                throw new OperationCanceledException(cancellationToken);
            }

            await task.ConfigureAwait(false);
        }
    }

    private sealed class SessionSubscription
    {
        private readonly ArchipelagoSession _session;
        private readonly ArchipelagoSocketHelperDelagates.PacketReceivedHandler _packetReceived;
        private readonly ArchipelagoSocketHelperDelagates.SocketClosedHandler _socketClosed;
        private readonly ArchipelagoSocketHelperDelagates.ErrorReceivedHandler _socketError;
        private readonly TaskCompletionSource<bool> _initialItemsReceived =
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool _attached;

        public SessionSubscription(
            ArchipelagoSession session,
            long epoch,
            Action<ArchipelagoSession, long, ArchipelagoPacketBase> packetReceived,
            Action<ArchipelagoSession, long, string> socketClosed,
            Action<ArchipelagoSession, long, Exception, string> socketError)
        {
            _session = session;
            _packetReceived = packet =>
            {
                packetReceived(session, epoch, packet);
                if (packet is ReceivedItemsPacket received && received.Index == 0)
                {
                    _initialItemsReceived.TrySetResult(true);
                }
            };
            _socketClosed = reason => socketClosed(session, epoch, reason);
            _socketError = (exception, message) =>
                socketError(session, epoch, exception, message);
        }

        public Task InitialItemsReceived => _initialItemsReceived.Task;

        public void Attach()
        {
            if (_attached)
            {
                return;
            }

            _session.Socket.PacketReceived += _packetReceived;
            _session.Socket.SocketClosed += _socketClosed;
            _session.Socket.ErrorReceived += _socketError;
            _attached = true;
        }

        public void Detach()
        {
            if (!_attached)
            {
                return;
            }

            _session.Socket.PacketReceived -= _packetReceived;
            _session.Socket.SocketClosed -= _socketClosed;
            _session.Socket.ErrorReceived -= _socketError;
            _attached = false;
        }
    }
}


