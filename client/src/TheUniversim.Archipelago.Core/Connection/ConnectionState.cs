using System.Collections.ObjectModel;

namespace TheUniversim.Archipelago.Core.Connection;

public enum ConnectionPhase
{
    Disconnected,
    Connecting,
    Authenticated,
    WaitingToReconnect,
    AuthenticationFailed,
}

public sealed class ConnectionRequest : IEquatable<ConnectionRequest>
{
    public ConnectionRequest(
        string host,
        int port,
        string slot,
        string? password,
        string clientId,
        bool useTls = false,
        bool allowInsecurePassword = false)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            throw new ArgumentException("Host must not be empty.", nameof(host));
        }

        if (port < 1 || port > 65_535)
        {
            throw new ArgumentOutOfRangeException(nameof(port));
        }

        if (string.IsNullOrWhiteSpace(slot))
        {
            throw new ArgumentException("Slot must not be empty.", nameof(slot));
        }

        if (string.IsNullOrWhiteSpace(clientId))
        {
            throw new ArgumentException("Client ID must not be empty.", nameof(clientId));
        }

        Host = host.Trim();
        Port = port;
        Slot = slot.Trim();
        Password = password ?? string.Empty;
        ClientId = clientId.Trim();
        UseTls = useTls;
        AllowInsecurePassword = allowInsecurePassword;
    }

    public string Host { get; }

    public int Port { get; }

    public string Slot { get; }

    public string Password { get; }

    public string ClientId { get; }

    public bool UseTls { get; }

    public bool AllowInsecurePassword { get; }

    public bool Equals(ConnectionRequest? other) =>
        other is not null
        && string.Equals(Host, other.Host, StringComparison.OrdinalIgnoreCase)
        && Port == other.Port
        && string.Equals(Slot, other.Slot, StringComparison.Ordinal)
        && string.Equals(Password, other.Password, StringComparison.Ordinal)
        && string.Equals(ClientId, other.ClientId, StringComparison.Ordinal)
        && UseTls == other.UseTls
        && AllowInsecurePassword == other.AllowInsecurePassword;

    public override bool Equals(object? obj) => Equals(obj as ConnectionRequest);

    public override int GetHashCode()
    {
        unchecked
        {
            int hash = StringComparer.OrdinalIgnoreCase.GetHashCode(Host);
            hash = (hash * 397) ^ Port;
            hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(Slot);
            hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(Password);
            hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(ClientId);
            hash = (hash * 397) ^ UseTls.GetHashCode();
            hash = (hash * 397) ^ AllowInsecurePassword.GetHashCode();
            return hash;
        }
    }

    public override string ToString() =>
        $"{Slot} at {(UseTls ? "wss" : "ws")}://{Host}:{Port}";
}

public sealed class ReceivedItem : IEquatable<ReceivedItem>
{
    public ReceivedItem(long itemId, long locationId, int playerId)
    {
        ItemId = itemId;
        LocationId = locationId;
        PlayerId = playerId;
    }

    public long ItemId { get; }

    public long LocationId { get; }

    public int PlayerId { get; }

    public bool Equals(ReceivedItem? other) =>
        other is not null
        && ItemId == other.ItemId
        && LocationId == other.LocationId
        && PlayerId == other.PlayerId;

    public override bool Equals(object? obj) => Equals(obj as ReceivedItem);

    public override int GetHashCode()
    {
        unchecked
        {
            int hash = ItemId.GetHashCode();
            hash = (hash * 397) ^ LocationId.GetHashCode();
            hash = (hash * 397) ^ PlayerId;
            return hash;
        }
    }
}

public sealed class ReceivedItemsBatch
{
    public ReceivedItemsBatch(int index, IEnumerable<ReceivedItem> items)
    {
        if (index < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        Index = index;
        Items = new ReadOnlyCollection<ReceivedItem>(
            (items ?? throw new ArgumentNullException(nameof(items))).ToArray());
    }

    public int Index { get; }

    public IReadOnlyList<ReceivedItem> Items { get; }
}

public sealed class ReceivedItemsSnapshot
{
    public static ReceivedItemsSnapshot Empty { get; } =
        new ReceivedItemsSnapshot(Array.Empty<ReceivedItem>());

    public ReceivedItemsSnapshot(IEnumerable<ReceivedItem> items)
    {
        Items = new ReadOnlyCollection<ReceivedItem>(
            (items ?? throw new ArgumentNullException(nameof(items))).ToArray());
    }

    public IReadOnlyList<ReceivedItem> Items { get; }

    public int NextIndex => Items.Count;
}

public sealed class ReceivedItemsApplyResult
{
    internal ReceivedItemsApplyResult(
        ReceivedItemsSnapshot snapshot,
        bool changed,
        bool syncRequired)
    {
        Snapshot = snapshot;
        Changed = changed;
        SyncRequired = syncRequired;
    }

    public ReceivedItemsSnapshot Snapshot { get; }

    public bool Changed { get; }

    public bool SyncRequired { get; }
}

public sealed class ReceivedItemAccumulator
{
    private readonly List<ReceivedItem> _items = new List<ReceivedItem>();

    public ReceivedItemsSnapshot Snapshot { get; private set; } = ReceivedItemsSnapshot.Empty;

    public ReceivedItemsApplyResult Apply(ReceivedItemsBatch batch)
    {
        if (batch is null)
        {
            throw new ArgumentNullException(nameof(batch));
        }

        if (batch.Index == 0)
        {
            bool changed = !SequenceMatches(_items, batch.Items);
            _items.Clear();
            _items.AddRange(batch.Items);
            Snapshot = new ReceivedItemsSnapshot(_items);
            return new ReceivedItemsApplyResult(Snapshot, changed, syncRequired: false);
        }

        if (batch.Index > _items.Count)
        {
            return new ReceivedItemsApplyResult(Snapshot, changed: false, syncRequired: true);
        }

        int overlap = _items.Count - batch.Index;
        int comparable = Math.Min(overlap, batch.Items.Count);
        for (int offset = 0; offset < comparable; offset++)
        {
            if (!_items[batch.Index + offset].Equals(batch.Items[offset]))
            {
                return new ReceivedItemsApplyResult(Snapshot, changed: false, syncRequired: true);
            }
        }

        if (batch.Items.Count <= overlap)
        {
            return new ReceivedItemsApplyResult(Snapshot, changed: false, syncRequired: false);
        }

        _items.AddRange(batch.Items.Skip(overlap));
        Snapshot = new ReceivedItemsSnapshot(_items);
        return new ReceivedItemsApplyResult(Snapshot, changed: true, syncRequired: false);
    }

    private static bool SequenceMatches(
        IReadOnlyList<ReceivedItem> left,
        IReadOnlyList<ReceivedItem> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        for (int index = 0; index < left.Count; index++)
        {
            if (!left[index].Equals(right[index]))
            {
                return false;
            }
        }

        return true;
    }
}

public sealed class ServerSlotIdentity : IEquatable<ServerSlotIdentity>
{
    public ServerSlotIdentity(string seedName, int team, int slot)
    {
        SeedName = string.IsNullOrWhiteSpace(seedName)
            ? throw new ArgumentException("Seed name must not be empty.", nameof(seedName))
            : seedName;
        if (team < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(team));
        }

        if (slot < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(slot));
        }

        Team = team;
        Slot = slot;
    }

    public string SeedName { get; }

    public int Team { get; }

    public int Slot { get; }

    public bool Equals(ServerSlotIdentity? other) =>
        other is not null
        && SeedName == other.SeedName
        && Team == other.Team
        && Slot == other.Slot;

    public override bool Equals(object? obj) => Equals(obj as ServerSlotIdentity);

    public override int GetHashCode()
    {
        unchecked
        {
            int hash = StringComparer.Ordinal.GetHashCode(SeedName);
            hash = (hash * 397) ^ Team;
            hash = (hash * 397) ^ Slot;
            return hash;
        }
    }
}

public sealed class LoginSnapshot
{

    public LoginSnapshot(
        IEnumerable<long> checkedLocations,
        ReceivedItemsSnapshot inventory,
        IReadOnlyDictionary<string, object> slotData,
        ServerSlotIdentity serverIdentity)
    {
        CheckedLocations = new ReadOnlyCollection<long>(
            (checkedLocations ?? throw new ArgumentNullException(nameof(checkedLocations)))
            .Distinct()
            .OrderBy(id => id)
            .ToArray());
        Inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        SlotData = slotData ?? throw new ArgumentNullException(nameof(slotData));
        ServerIdentity = serverIdentity
            ?? throw new ArgumentNullException(nameof(serverIdentity));
    }

    public IReadOnlyCollection<long> CheckedLocations { get; }

    public ReceivedItemsSnapshot Inventory { get; }

    public IReadOnlyDictionary<string, object> SlotData { get; }

    public ServerSlotIdentity ServerIdentity { get; }
}

public sealed class ReconnectBackoff
{
    public static ReconnectBackoff Default { get; } = new ReconnectBackoff(
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(30));

    public ReconnectBackoff(TimeSpan initialDelay, TimeSpan maximumDelay)
    {
        if (initialDelay <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(initialDelay));
        }

        if (maximumDelay < initialDelay)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumDelay));
        }

        InitialDelay = initialDelay;
        MaximumDelay = maximumDelay;
    }

    public TimeSpan InitialDelay { get; }

    public TimeSpan MaximumDelay { get; }

    public TimeSpan DelayForFailure(int failureCount)
    {
        if (failureCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(failureCount));
        }

        double multiplier = Math.Pow(2, Math.Min(failureCount - 1, 30));
        double ticks = Math.Min(InitialDelay.Ticks * multiplier, MaximumDelay.Ticks);
        return TimeSpan.FromTicks((long)ticks);
    }
}

public sealed class ConnectionAttempt
{
    internal ConnectionAttempt(long sessionEpoch, ConnectionRequest request)
    {
        SessionEpoch = sessionEpoch;
        Request = request;
    }

    public long SessionEpoch { get; }

    public ConnectionRequest Request { get; }
}

public sealed class ConnectionState
{
    internal ConnectionState(
        ConnectionPhase phase,
        long sessionEpoch,
        ConnectionRequest? request,
        LoginSnapshot? login,
        TimeSpan? retryDelay,
        string? error)
    {
        Phase = phase;
        SessionEpoch = sessionEpoch;
        Request = request;
        Login = login;
        RetryDelay = retryDelay;
        Error = error;
    }

    public ConnectionPhase Phase { get; }

    public long SessionEpoch { get; }

    public ConnectionRequest? Request { get; }

    public LoginSnapshot? Login { get; }

    public TimeSpan? RetryDelay { get; }

    public string? Error { get; }
}

public sealed class ConnectionStateMachine
{
    private readonly ReconnectBackoff _backoff;
    private long _nextEpoch;
    private int _consecutiveFailures;

    public ConnectionStateMachine(ReconnectBackoff backoff)
    {
        _backoff = backoff ?? throw new ArgumentNullException(nameof(backoff));
        Current = NewState(ConnectionPhase.Disconnected, 0, null, null, null, null);
    }

    public ConnectionState Current { get; private set; }

    public ConnectionAttempt? BeginConnect(ConnectionRequest request)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (Current.Phase == ConnectionPhase.Connecting
            || (Current.Phase == ConnectionPhase.Authenticated
                && request.Equals(Current.Request)))
        {
            return null;
        }

        return StartAttempt(request);
    }

    public ConnectionAttempt? BeginReconnect()
    {
        if (Current.Phase != ConnectionPhase.WaitingToReconnect
            || Current.Request is null)
        {
            return null;
        }

        return StartAttempt(Current.Request);
    }

    public bool MarkAuthenticated(ConnectionAttempt attempt, LoginSnapshot login)
    {
        if (!IsCurrent(attempt) || Current.Phase != ConnectionPhase.Connecting)
        {
            return false;
        }

        _consecutiveFailures = 0;
        Current = NewState(
            ConnectionPhase.Authenticated,
            attempt.SessionEpoch,
            attempt.Request,
            login ?? throw new ArgumentNullException(nameof(login)),
            null,
            null);
        return true;
    }

    public bool MarkConnectionFailure(ConnectionAttempt attempt, string error)
    {
        if (!IsCurrent(attempt) || Current.Phase != ConnectionPhase.Connecting)
        {
            return false;
        }

        MoveToBackoff(attempt.SessionEpoch, attempt.Request, error);
        return true;
    }

    public bool MarkAuthenticationFailure(ConnectionAttempt attempt, string error)
    {
        if (!IsCurrent(attempt) || Current.Phase != ConnectionPhase.Connecting)
        {
            return false;
        }

        Current = NewState(
            ConnectionPhase.AuthenticationFailed,
            attempt.SessionEpoch,
            attempt.Request,
            null,
            null,
            error);
        return true;
    }

    public bool MarkSocketLost(long sessionEpoch, string error)
    {
        if (Current.Phase != ConnectionPhase.Authenticated
            || Current.SessionEpoch != sessionEpoch
            || Current.Request is null)
        {
            return false;
        }

        MoveToBackoff(sessionEpoch, Current.Request, error);
        return true;
    }

    public bool CancelAttempt(ConnectionAttempt attempt)
    {
        if (!IsCurrent(attempt) || Current.Phase != ConnectionPhase.Connecting)
        {
            return false;
        }

        InvalidateSession();
        return true;
    }

    public void ManualDisconnect() => InvalidateSession();

    private ConnectionAttempt StartAttempt(ConnectionRequest request)
    {
        long epoch = ++_nextEpoch;
        var attempt = new ConnectionAttempt(epoch, request);
        Current = NewState(ConnectionPhase.Connecting, epoch, request, null, null, null);
        return attempt;
    }

    private bool IsCurrent(ConnectionAttempt attempt) =>
        attempt is not null
        && attempt.SessionEpoch == Current.SessionEpoch
        && attempt.Request.Equals(Current.Request);

    private void MoveToBackoff(long epoch, ConnectionRequest request, string error)
    {
        _consecutiveFailures++;
        Current = NewState(
            ConnectionPhase.WaitingToReconnect,
            epoch,
            request,
            null,
            _backoff.DelayForFailure(_consecutiveFailures),
            error);
    }

    private void InvalidateSession()
    {
        _nextEpoch++;
        _consecutiveFailures = 0;
        Current = NewState(ConnectionPhase.Disconnected, _nextEpoch, null, null, null, null);
    }

    private static ConnectionState NewState(
        ConnectionPhase phase,
        long epoch,
        ConnectionRequest? request,
        LoginSnapshot? login,
        TimeSpan? retryDelay,
        string? error) =>
        new ConnectionState(phase, epoch, request, login, retryDelay, error);
}
