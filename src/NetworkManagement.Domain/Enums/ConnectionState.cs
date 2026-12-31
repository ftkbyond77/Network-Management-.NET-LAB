namespace NetworkManagement.Domain.Enums;

public enum ConnectionState
{
    /// <summary>The client sent packets but no answer was seen.</summary>
    Attempted,

    /// <summary>Packets were seen in both directions.</summary>
    Active,

    /// <summary>A TCP FIN or RST was seen.</summary>
    Closed,

    /// <summary>No packets for a while. How it ended is unknown.</summary>
    TimedOut
}
