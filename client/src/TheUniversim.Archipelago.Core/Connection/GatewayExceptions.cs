namespace TheUniversim.Archipelago.Core.Connection;

public class ArchipelagoGatewayException : Exception
{
    public ArchipelagoGatewayException(string message)
        : base(message)
    {
    }

    public ArchipelagoGatewayException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

public sealed class ArchipelagoAuthenticationException : ArchipelagoGatewayException
{
    public ArchipelagoAuthenticationException(string message)
        : base(message)
    {
    }
}

public sealed class ArchipelagoCompatibilityException : ArchipelagoGatewayException
{
    public ArchipelagoCompatibilityException(string message)
        : base(message)
    {
    }
}

public sealed class InsecurePasswordException : ArchipelagoGatewayException
{
    public InsecurePasswordException()
        : base("Password transmission over remote ws:// requires explicit confirmation.")
    {
    }
}
