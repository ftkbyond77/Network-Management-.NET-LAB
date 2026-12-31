using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Domain.Entities;

/// <summary>
/// A conversation reconstructed from packets. It is an observation: packets
/// sent before the capture began, or dropped, are not part of it.
/// </summary>
public class ConnectionRecord
{
    public long Id { get; set; }
    public int CollectorId { get; set; }

    /// <summary>Same value for both directions of the conversation.</summary>
    public string Key { get; set; } = string.Empty;
    public TransportProtocol Protocol { get; set; }
    public string ClientIp { get; set; } = string.Empty;
    public int ClientPort { get; set; }
    public string ServerIp { get; set; } = string.Empty;
    public int ServerPort { get; set; }
    public ConnectionState State { get; set; }
    public DateTime FirstSeenUtc { get; set; }
    public DateTime LastSeenUtc { get; set; }
    public long BytesToServer { get; set; }
    public long BytesToClient { get; set; }
    public long Packets { get; set; }

    /// <summary>The program on the collector's computer that used the connection.</summary>
    public string? Process { get; set; }

    /// <summary>Name of the server, learned from a DNS answer.</summary>
    public string? ServerName { get; set; }
}
