using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Application.Contracts;

/// <summary>Everything a collector saw in one time window.</summary>
public record TrafficBatch
{
    /// <summary>Lets the server ignore a batch that is sent again after a timeout.</summary>
    public required Guid BatchId { get; init; }
    public required string CollectorName { get; init; }
    public required string InterfaceName { get; init; }
    public required DateTime WindowStartUtc { get; init; }

    /// <summary>Measured, not assumed: bandwidth is bytes divided by real elapsed time.</summary>
    public required double DurationMs { get; init; }

    public long BytesIn { get; init; }
    public long BytesOut { get; init; }
    public long PacketsIn { get; init; }
    public long PacketsOut { get; init; }
    public long PacketsDropped { get; init; }
    public PacketSizes Sizes { get; init; } = new(0, 0, 0, 0);

    /// <summary>Flows left out because the window had too many. Totals still include them.</summary>
    public int FlowsOmitted { get; init; }

    public IReadOnlyList<FlowRecord> Flows { get; init; } = [];
    public IReadOnlyList<ProtocolTotal> Protocols { get; init; } = [];
    public IReadOnlyList<DnsQueryTotal> DnsQueries { get; init; } = [];
}

/// <summary>One direction of a conversation.</summary>
public record FlowRecord(
    string SourceIp,
    string DestinationIp,
    int SourcePort,
    int DestinationPort,
    TransportProtocol Protocol,
    bool IsOutbound,
    long Packets,
    long Bytes,
    int SynCount,
    int FinCount,
    int RstCount,
    DateTime FirstSeenUtc,
    DateTime LastSeenUtc,

    /// <summary>The program on the collector's computer, when the operating system tells.</summary>
    string? Process = null,

    /// <summary>Name of the other side, learned from a DNS answer.</summary>
    string? RemoteName = null
);

public record ProtocolTotal(TransportProtocol Protocol, long Packets, long Bytes);

public record DnsQueryTotal(string Name, int Count);

/// <summary>Packet counts by size in bytes.</summary>
public record PacketSizes(long UpTo127, long UpTo511, long UpTo1023, long Larger);
