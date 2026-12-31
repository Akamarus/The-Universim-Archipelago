using System.Net;

namespace TheUniversim.Archipelago.Core.Connection;

public static class ConnectionEndpoint
{
    public static Uri BuildUri(ConnectionRequest request)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        string host = request.Host;
        if (host.Length >= 2 && host[0] == '[' && host[host.Length - 1] == ']')
        {
            host = host.Substring(1, host.Length - 2);
        }

        return new UriBuilder(
            request.UseTls ? "wss" : "ws",
            host,
            request.Port).Uri;
    }

    public static bool CanTransmitPassword(ConnectionRequest request)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        return string.IsNullOrEmpty(request.Password)
            || request.UseTls
            || request.AllowInsecurePassword
            || IsLoopback(request.Host);
    }

    private static bool IsLoopback(string host)
    {
        string normalized = host.Trim('[', ']');
        if (string.Equals(normalized, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return IPAddress.TryParse(normalized, out IPAddress? address)
            && IPAddress.IsLoopback(address);
    }
}
