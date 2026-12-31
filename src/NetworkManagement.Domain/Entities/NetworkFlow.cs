using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Domain.Entities;

/// <summary>Packets with the same addresses, ports and protocol in one time window.</summary>
public class NetworkFlow
{
    public long Id { get; set; }
    public int CollectorId { get; set; }
    public string InterfaceName { get; set; } = string.Empty;
    public DateTime TimeUtc { get; set; }
    public string SourceIp { get; set; } = string.Empty;
    public string DestinationIp { get; set; } = string.Empty;
    public int SourcePort { get; set; }
    public int DestinationPort { get; set; }
    public TransportProtocol Protocol { get; set; }
    public bool IsOutbound { get; set; }
    public long Packets { get; set; }
    public long Bytes { get; set; }
    public int SynCount { get; set; }
    public string? Process { get; set; }
}

public class DnsQueryCount
{
    public long Id { get; set; }
    public int CollectorId { get; set; }
    public DateTime TimeUtc { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Count { get; set; }
}
