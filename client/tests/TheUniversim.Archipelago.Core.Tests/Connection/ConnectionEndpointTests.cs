using TheUniversim.Archipelago.Core.Connection;

namespace TheUniversim.Archipelago.Core.Tests.Connection;

public sealed class ConnectionEndpointTests
{
    [Theory]
    [InlineData("localhost", 38281, false, "ws://localhost:38281/")]
    [InlineData("127.0.0.1", 40000, true, "wss://127.0.0.1:40000/")]
    [InlineData("::1", 38281, false, "ws://[::1]:38281/")]
    [InlineData("[::1]", 38281, true, "wss://[::1]:38281/")]
    public void Builds_explicit_websocket_uris(
        string host,
        int port,
        bool useTls,
        string expected)
    {
        var request = new ConnectionRequest(
            host,
            port,
            "Slot",
            string.Empty,
            "id",
            useTls);

        Assert.Equal(expected, ConnectionEndpoint.BuildUri(request).AbsoluteUri);
    }

    [Fact]
    public void Password_over_remote_plaintext_requires_explicit_confirmation()
    {
        var unsafeRequest = new ConnectionRequest(
            "example.org",
            38281,
            "Slot",
            "password",
            "id",
            useTls: false);
        var confirmed = new ConnectionRequest(
            "example.org",
            38281,
            "Slot",
            "password",
            "id",
            useTls: false,
            allowInsecurePassword: true);

        Assert.False(ConnectionEndpoint.CanTransmitPassword(unsafeRequest));
        Assert.True(ConnectionEndpoint.CanTransmitPassword(confirmed));
    }

    [Theory]
    [InlineData("localhost")]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    public void Loopback_plaintext_password_does_not_need_confirmation(string host)
    {
        var request = new ConnectionRequest(
            host,
            38281,
            "Slot",
            "password",
            "id",
            useTls: false);

        Assert.True(ConnectionEndpoint.CanTransmitPassword(request));
    }
}
