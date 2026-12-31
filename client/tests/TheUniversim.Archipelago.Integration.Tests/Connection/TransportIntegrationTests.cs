using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TheUniversim.Archipelago.Core.Catalog;
using TheUniversim.Archipelago.Core.Connection;
using TheUniversim.Archipelago.Plugin.Connection;

namespace TheUniversim.Archipelago.Integration.Tests.Connection;

public sealed class TransportIntegrationTests
{
    [Fact]
    public async Task Loopback_ws_authenticates_receives_items_and_detects_drop()
    {
        await using var server = await LoopbackArchipelagoServer.StartAsync();
        var logs = new List<string>();
        using var gateway = new ArchipelagoGateway(
            new Version(0, 1, 0),
            logs.Add,
            logs.Add);
        var dropped = new TaskCompletionSource<ConnectionState>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        gateway.StateChanged += state =>
        {
            if (state.Phase == ConnectionPhase.WaitingToReconnect)
            {
                dropped.TrySetResult(state);
            }
        };

        ConnectionRequest request = RequestFor(server, password: "transport-secret");
        LoginSnapshot login = await gateway.ConnectAsync(request, CancellationToken.None)
            .WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(new[] { 35_272_001L }, login.Inventory.Items.Select(item => item.ItemId));
        Assert.Equal(1, login.Inventory.NextIndex);
        Assert.Equal("transport-test", login.ServerIdentity.SeedName);
        Assert.Equal(1, login.ServerIdentity.Team);
        Assert.Equal(1, login.ServerIdentity.Slot);
        Assert.Contains("\"game\":\"The Universim\"", server.ConnectPacket, StringComparison.Ordinal);
        Assert.Contains("\"name\":\"Universim Prototype\"", server.ConnectPacket, StringComparison.Ordinal);
        Assert.Contains("\"uuid\":\"transport-client\"", server.ConnectPacket, StringComparison.Ordinal);
        Assert.Contains("\"password\":\"transport-secret\"", server.ConnectPacket, StringComparison.Ordinal);
        Assert.DoesNotContain(logs, line => line.Contains("transport-secret", StringComparison.Ordinal));

        await server.DropClientAsync();
        ConnectionState state = await dropped.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(TimeSpan.FromSeconds(1), state.RetryDelay);
        Assert.Equal("SocketError", state.Error);
    }

    [Fact]
    public async Task Energy_link_uses_team_and_matches_only_its_own_reply()
    {
        await using var server = await LoopbackArchipelagoServer.StartAsync();
        using var gateway = new ArchipelagoGateway(new Version(0, 1, 0), _ => { }, _ => { });
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        long epoch = -1;
        gateway.StateChanged += state => epoch = state.SessionEpoch;
        await gateway.ConnectAsync(RequestFor(server, password: ""), timeout.Token);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            gateway.ExchangeEnergyAsync(epoch - 1, 1, timeout.Token));
        var transfer = gateway.ExchangeEnergyAsync(epoch, -10_000_000, timeout.Token);
        var packet = await server.EnergyPacket.Task.WaitAsync(timeout.Token);
        Assert.Equal("EnergyLink1", packet.GetProperty("key").GetString());
        Assert.True(packet.GetProperty("want_reply").GetBoolean());
        var operations = packet.GetProperty("operations");
        Assert.Equal("add", operations[0].GetProperty("operation").GetString());
        Assert.Equal(-10_000_000, operations[0].GetProperty("value").GetInt64());
        Assert.Equal("max", operations[1].GetProperty("operation").GetString());
        Assert.Equal(0, operations[1].GetProperty("value").GetInt64());
        string Reply(string? id, long original) => JsonSerializer.Serialize(new[] {
            new { cmd="SetReply", key="EnergyLink1", universim_request=id, original_value=original, value=0 }
        });
        await server.SendToClientAsync(Reply("other-player", 100));
        await server.SendToClientAsync(Reply(packet.GetProperty("universim_request").GetString(), 7_750_000));
        Assert.Equal(-7_750_000, await transfer);
    }

    [Fact]
    public async Task Changing_ports_replaces_the_transport_session()
    {
        await using var first = await LoopbackArchipelagoServer.StartAsync();
        await using var second = await LoopbackArchipelagoServer.StartAsync();
        using var gateway = new ArchipelagoGateway(new Version(0, 1, 0));
        ConnectionState? latest = null;
        gateway.StateChanged += state => latest = state;

        await gateway.ConnectAsync(RequestFor(first), CancellationToken.None)
            .WaitAsync(TimeSpan.FromSeconds(10));
        await gateway.ConnectAsync(RequestFor(second), CancellationToken.None)
            .WaitAsync(TimeSpan.FromSeconds(10));

        Assert.NotEqual(first.Port, second.Port);
        Assert.NotEmpty(first.ConnectPacket);
        Assert.NotEmpty(second.ConnectPacket);

        await first.DropClientAsync();
        await Task.Delay(100);
        Assert.Equal(ConnectionPhase.Authenticated, latest?.Phase);
        Assert.Equal(second.Port, latest?.Request?.Port);
    }

    [Fact]
    public async Task Item_index_gap_requests_sync_and_resubmits_location_outbox()
    {
        await using var server = await LoopbackArchipelagoServer.StartAsync();
        using var gateway = new ArchipelagoGateway(new Version(0, 1, 0));
        await gateway.ConnectAsync(RequestFor(server), CancellationToken.None)
            .WaitAsync(TimeSpan.FromSeconds(10));

        await gateway.SubmitLocationsAsync(
            new[] { 35_273_001L },
            CancellationToken.None);
        await server.WaitForCommandCountAsync("LocationChecks", 1);

        await server.SendToClientAsync(
            "[{\"cmd\":\"ReceivedItems\",\"index\":3,\"items\":[]}]");

        await server.WaitForCommandCountAsync("Sync", 1);
        await server.WaitForCommandCountAsync("LocationChecks", 2);
    }

    [Fact]
    public async Task IPv6_loopback_uri_connects_when_the_platform_supports_it()
    {
        if (!Socket.OSSupportsIPv6)
        {
            return;
        }

        await using var server = await LoopbackArchipelagoServer.StartAsync(useIpv6: true);
        using var gateway = new ArchipelagoGateway(new Version(0, 1, 0));

        LoginSnapshot login = await gateway.ConnectAsync(
                RequestFor(server),
                CancellationToken.None)
            .WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal("exact_catalog", login.SlotData["compatibility_policy"].ToString());
    }

    [Fact]
    public async Task Self_signed_wss_certificate_is_rejected_without_a_bypass()
    {
        using X509Certificate2 certificate = CreateSelfSignedCertificate();
        await using var server = await LoopbackArchipelagoServer.StartAsync(
            useTls: true,
            certificate: certificate);
        using var gateway = new ArchipelagoGateway(new Version(0, 1, 0));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        ArchipelagoGatewayException exception = await Assert.ThrowsAsync<ArchipelagoGatewayException>(
            () => gateway.ConnectAsync(RequestFor(server, useTls: true), timeout.Token));

        Assert.NotNull(exception.InnerException);
        Assert.False(server.WebSocketAccepted);
    }

    [Fact]
    public async Task Server_cannot_substitute_a_slot_for_another_game()
    {
        await using var server = await LoopbackArchipelagoServer.StartAsync(
            slotGame: "Another Game");
        using var gateway = new ArchipelagoGateway(new Version(0, 1, 0));

        ArchipelagoCompatibilityException exception =
            await Assert.ThrowsAsync<ArchipelagoCompatibilityException>(
                () => gateway.ConnectAsync(RequestFor(server), CancellationToken.None));

        Assert.Contains("not for The Universim", exception.Message, StringComparison.Ordinal);
    }

    private static ConnectionRequest RequestFor(
        LoopbackArchipelagoServer server,
        string password = "",
        bool useTls = false) =>
        new ConnectionRequest(
            server.Host,
            server.Port,
            "Universim Prototype",
            password,
            "transport-client",
            useTls);

    private static X509Certificate2 CreateSelfSignedCertificate()
    {
        using RSA key = RSA.Create(2048);
        var request = new CertificateRequest(
            "CN=localhost",
            key,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(
            new X509BasicConstraintsExtension(false, false, 0, false));
        request.CertificateExtensions.Add(
            new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, false));
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        return request.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddMinutes(-5),
            DateTimeOffset.UtcNow.AddHours(1));
    }

    private sealed class LoopbackArchipelagoServer : IAsyncDisposable
    {
        private readonly WebApplication _application;
        private readonly TaskCompletionSource<WebSocket> _client =
            new TaskCompletionSource<WebSocket>(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<string> _connectPacket =
            new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource<JsonElement> EnergyPacket = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly object _commandsSync = new object();
        private readonly List<string> _commands = new List<string>();

        private LoopbackArchipelagoServer(
            WebApplication application,
            string host,
            int port)
        {
            _application = application;
            Host = host;
            Port = port;
        }

        public string Host { get; }

        public int Port { get; }

        public string ConnectPacket => _connectPacket.Task.IsCompletedSuccessfully
            ? _connectPacket.Task.Result
            : string.Empty;

        public bool WebSocketAccepted => _client.Task.IsCompletedSuccessfully;

        public static async Task<LoopbackArchipelagoServer> StartAsync(
            bool useIpv6 = false,
            bool useTls = false,
            X509Certificate2? certificate = null,
            string slotGame = "The Universim")
        {
            WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
            builder.Logging.ClearProviders();
            IPAddress address = useIpv6 ? IPAddress.IPv6Loopback : IPAddress.Loopback;
            builder.WebHost.ConfigureKestrel(options =>
            {
                options.Listen(address, 0, endpoint =>
                {
                    if (useTls)
                    {
                        endpoint.UseHttps(new HttpsConnectionAdapterOptions
                        {
                            ServerCertificate = certificate
                                ?? throw new ArgumentNullException(nameof(certificate)),
                        });
                    }
                });
            });

            WebApplication application = builder.Build();
            application.UseWebSockets();
            LoopbackArchipelagoServer? server = null;
            application.Run(async context =>
            {
                if (!context.WebSockets.IsWebSocketRequest)
                {
                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                    return;
                }

                WebSocket socket = await context.WebSockets.AcceptWebSocketAsync(
                    new WebSocketAcceptContext
                    {
                        DangerousEnableCompression = true,
                    });
                server!._client.TrySetResult(socket);
                await SendTextAsync(socket, RoomInfoJson(), context.RequestAborted);

                while (socket.State == WebSocketState.Open)
                {
                    string packet = await ReceiveTextAsync(socket, context.RequestAborted);
                    server!.RecordCommands(packet);
                    if (ContainsCommand(packet, "Connect"))
                    {
                        server._connectPacket.TrySetResult(packet);
                        await SendTextAsync(socket, ConnectedJson(slotGame), context.RequestAborted);
                        break;
                    }
                }

                try
                {
                    while (socket.State == WebSocketState.Open)
                    {
                        string packet = await ReceiveTextAsync(socket, context.RequestAborted);
                        server!.RecordCommands(packet);
                    }
                }
                catch (Exception exception) when (
                    exception is WebSocketException
                    || exception is OperationCanceledException)
                {
                }
            });

            await application.StartAsync();
            IServerAddressesFeature addresses = application.Services
                .GetRequiredService<IServer>()
                .Features
                .Get<IServerAddressesFeature>()
                ?? throw new InvalidOperationException("Kestrel did not publish its address.");
            Uri endpointUri = new Uri(Assert.Single(addresses.Addresses));
            server = new LoopbackArchipelagoServer(
                application,
                useIpv6 ? "::1" : "127.0.0.1",
                endpointUri.Port);
            return server;
        }

        public async Task DropClientAsync()
        {
            WebSocket socket = await _client.Task.WaitAsync(TimeSpan.FromSeconds(5));
            try
            {
                socket.Abort();
                socket.Dispose();
            }
            catch (ObjectDisposedException)
            {
                // A replaced session may already have completed its close handshake.
            }
        }

        public async Task SendToClientAsync(string packet)
        {
            WebSocket socket = await _client.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await SendTextAsync(socket, packet, CancellationToken.None);
        }

        public async Task WaitForCommandCountAsync(string command, int expected)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while (!timeout.IsCancellationRequested)
            {
                lock (_commandsSync)
                {
                    if (_commands.Count(value => value == command) >= expected)
                    {
                        return;
                    }
                }

                await Task.Delay(10, timeout.Token);
            }

            throw new TimeoutException(
                $"Did not receive {expected} {command} packets.");
        }

        public async ValueTask DisposeAsync()
        {
            await _application.StopAsync();
            await _application.DisposeAsync();
        }

        private static bool ContainsCommand(string packet, string command)
        {
            using JsonDocument document = JsonDocument.Parse(packet);
            return document.RootElement.EnumerateArray().Any(element =>
                element.TryGetProperty("cmd", out JsonElement value)
                && value.GetString() == command);
        }

        private void RecordCommands(string packet)
        {
            using JsonDocument document = JsonDocument.Parse(packet);
            lock (_commandsSync)
            {
                foreach (JsonElement element in document.RootElement.EnumerateArray())
                {
                    if (element.TryGetProperty("cmd", out JsonElement value)
                        && value.GetString() is string command)
                    {
                        if (command == "Set") EnergyPacket.TrySetResult(element.Clone());
                        _commands.Add(command);
                    }
                }
            }
        }

        private static string RoomInfoJson() =>
            "[{\"cmd\":\"RoomInfo\",\"version\":{\"major\":0,\"minor\":6,\"build\":7,\"class\":\"Version\"},"
            + "\"generator_version\":{\"major\":0,\"minor\":6,\"build\":7,\"class\":\"Version\"},"
            + "\"tags\":[],\"password\":false,\"permissions\":{},\"hint_cost\":10,"
            + "\"location_check_points\":1,\"players\":[],\"games\":[],"
            + "\"datapackage_checksums\":{},\"seed_name\":\"transport-test\",\"time\":0}]";

        private static string ConnectedJson(string slotGame) =>
            "[{\"cmd\":\"Connected\",\"team\":1,\"slot\":1,"
            + "\"players\":[{\"team\":1,\"slot\":1,\"alias\":\"Universim Prototype\",\"name\":\"Universim Prototype\"}],"
            + "\"missing_locations\":[35273001],\"checked_locations\":[],"
            + "\"slot_info\":{\"1\":{\"name\":\"Universim Prototype\",\"game\":\""
            + slotGame
            + "\",\"type\":1,\"group_members\":[]}},"
            + "\"slot_data\":{\"catalog_version\":1,\"catalog_sha256\":\""
            + TheUniversim.Archipelago.Core.Progression.SyncRules.Load().CanonicalSha256
            + "\",\"client_min_version\":\"0.1.0\",\"compatibility_policy\":\"exact_catalog\"}},"
            + "{\"cmd\":\"ReceivedItems\",\"index\":0,\"items\":[{\"item\":35272001,\"location\":35273001,\"player\":1,\"flags\":1}]}]";

        private static async Task SendTextAsync(
            WebSocket socket,
            string text,
            CancellationToken cancellationToken)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            await socket.SendAsync(
                new ArraySegment<byte>(bytes),
                WebSocketMessageType.Text,
                true,
                cancellationToken);
        }

        private static async Task<string> ReceiveTextAsync(
            WebSocket socket,
            CancellationToken cancellationToken)
        {
            using var stream = new MemoryStream();
            var buffer = new byte[4096];
            WebSocketReceiveResult result;
            do
            {
                result = await socket.ReceiveAsync(
                    new ArraySegment<byte>(buffer),
                    cancellationToken);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    return "[]";
                }

                stream.Write(buffer, 0, result.Count);
            }
            while (!result.EndOfMessage);

            return Encoding.UTF8.GetString(stream.ToArray());
        }
    }
}

