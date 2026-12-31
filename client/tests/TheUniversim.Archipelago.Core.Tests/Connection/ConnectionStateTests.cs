using TheUniversim.Archipelago.Core.Connection;

namespace TheUniversim.Archipelago.Core.Tests.Connection;

public sealed class ConnectionStateTests
{
    private static readonly ConnectionRequest Request = new ConnectionRequest(
        "localhost",
        38281,
        "Universim Prototype",
        "secret",
        "stable-client-id");

    [Fact]
    public void Connect_authenticate_disconnect_follows_explicit_states()
    {
        var machine = new ConnectionStateMachine(new ReconnectBackoff(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(30)));

        ConnectionAttempt attempt = Assert.IsType<ConnectionAttempt>(machine.BeginConnect(Request));
        Assert.Equal(ConnectionPhase.Connecting, machine.Current.Phase);
        Assert.Null(machine.BeginConnect(Request));

        var login = new LoginSnapshot(
            new[] { 35_273_001L },
            ReceivedItemsSnapshot.Empty,
            new Dictionary<string, object>(),
            new ServerSlotIdentity("seed-2026", 0, 1));
        Assert.True(machine.MarkAuthenticated(attempt, login));
        Assert.Equal(ConnectionPhase.Authenticated, machine.Current.Phase);
        Assert.Same(login, machine.Current.Login);

        machine.ManualDisconnect();
        Assert.Equal(ConnectionPhase.Disconnected, machine.Current.Phase);
        Assert.Null(machine.Current.Request);
    }

    [Fact]
    public void Socket_loss_uses_capped_exponential_backoff_and_success_resets_it()
    {
        var machine = new ConnectionStateMachine(new ReconnectBackoff(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(4)));
        ConnectionAttempt first = Assert.IsType<ConnectionAttempt>(machine.BeginConnect(Request));
        Assert.True(machine.MarkAuthenticated(first, Login()));

        Assert.True(machine.MarkSocketLost(first.SessionEpoch, "closed"));
        Assert.Equal(TimeSpan.FromSeconds(1), machine.Current.RetryDelay);

        ConnectionAttempt second = Assert.IsType<ConnectionAttempt>(machine.BeginReconnect());
        Assert.True(machine.MarkConnectionFailure(second, "refused"));
        Assert.Equal(TimeSpan.FromSeconds(2), machine.Current.RetryDelay);

        ConnectionAttempt third = Assert.IsType<ConnectionAttempt>(machine.BeginReconnect());
        Assert.True(machine.MarkConnectionFailure(third, "refused"));
        Assert.Equal(TimeSpan.FromSeconds(4), machine.Current.RetryDelay);

        ConnectionAttempt fourth = Assert.IsType<ConnectionAttempt>(machine.BeginReconnect());
        Assert.True(machine.MarkAuthenticated(fourth, Login()));
        Assert.Equal(ConnectionPhase.Authenticated, machine.Current.Phase);

        Assert.True(machine.MarkSocketLost(fourth.SessionEpoch, "closed again"));
        Assert.Equal(TimeSpan.FromSeconds(1), machine.Current.RetryDelay);
    }

    [Fact]
    public void Authentication_failure_waits_for_a_new_manual_connect()
    {
        var machine = new ConnectionStateMachine(ReconnectBackoff.Default);
        ConnectionAttempt attempt = Assert.IsType<ConnectionAttempt>(machine.BeginConnect(Request));

        Assert.True(machine.MarkAuthenticationFailure(attempt, "InvalidSlot"));

        Assert.Equal(ConnectionPhase.AuthenticationFailed, machine.Current.Phase);
        Assert.Null(machine.Current.RetryDelay);
        Assert.Null(machine.BeginReconnect());
        Assert.NotNull(machine.BeginConnect(Request));
    }

    [Fact]
    public void Changed_endpoint_and_cancellation_invalidate_old_callbacks()
    {
        var machine = new ConnectionStateMachine(ReconnectBackoff.Default);
        ConnectionAttempt oldAttempt = Assert.IsType<ConnectionAttempt>(machine.BeginConnect(Request));
        machine.CancelAttempt(oldAttempt);
        Assert.Equal(ConnectionPhase.Disconnected, machine.Current.Phase);

        var changed = new ConnectionRequest(
            "example.org",
            49100,
            "Other Slot",
            "different secret",
            "stable-client-id");
        ConnectionAttempt current = Assert.IsType<ConnectionAttempt>(machine.BeginConnect(changed));

        Assert.False(machine.MarkAuthenticated(oldAttempt, Login()));
        Assert.False(machine.MarkSocketLost(oldAttempt.SessionEpoch, "stale close"));
        Assert.Equal(ConnectionPhase.Connecting, machine.Current.Phase);
        Assert.Equal(changed, machine.Current.Request);

        Assert.True(machine.MarkAuthenticated(current, Login()));
        Assert.Equal(ConnectionPhase.Authenticated, machine.Current.Phase);
    }

    [Fact]
    public void Connection_request_never_displays_the_password()
    {
        string display = Request.ToString();

        Assert.Contains("localhost:38281", display, StringComparison.Ordinal);
        Assert.Contains("Universim Prototype", display, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", display, StringComparison.Ordinal);
    }

    [Fact]
    public void Authenticated_login_exposes_validated_server_slot_identity()
    {
        var identity = new ServerSlotIdentity("seed-2026", 2, 7);
        var login = new LoginSnapshot(
            Array.Empty<long>(),
            ReceivedItemsSnapshot.Empty,
            new Dictionary<string, object>(),
            identity);

        Assert.Same(identity, login.ServerIdentity);
        Assert.Equal("seed-2026", login.ServerIdentity.SeedName);
        Assert.Equal(2, login.ServerIdentity.Team);
        Assert.Equal(7, login.ServerIdentity.Slot);
        Assert.Throws<ArgumentException>(() =>
            new ServerSlotIdentity(" ", 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ServerSlotIdentity("seed", -1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ServerSlotIdentity("seed", 0, 0));
    }

    private static LoginSnapshot Login() => new LoginSnapshot(
        Array.Empty<long>(),
        ReceivedItemsSnapshot.Empty,
        new Dictionary<string, object>(),
        new ServerSlotIdentity("test-seed", 0, 1));
}
