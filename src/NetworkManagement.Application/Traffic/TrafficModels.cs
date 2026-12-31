using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Application.Traffic;

public record TrafficFilter(
    DateTime FromUtc,
    DateTime ToUtc,
    int? CollectorId = null,
    string? InterfaceName = null,
    TransportProtocol? Protocol = null,
    string? IpAddress = null,
    int? Port = null
);

public record PageRequest(int Page, int PageSize, string? Sort = null, bool Descending = true);

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, long TotalCount);

public record TrafficOverview(
    long Packets, long Bytes, long BytesIn, long BytesOut, long PacketsDropped,
    int UniqueSources, int UniqueDestinations, int UniqueAddresses, double AveragePacketBytes);

public record ProtocolUsage(TransportProtocol Protocol, long Packets, long Bytes);

public record AddressUsage(string IpAddress, string? DeviceName, long Packets, long Bytes);

public record PortUsage(int Port, TransportProtocol Protocol, string? LikelyService, long Packets, long Bytes);

public record InterfaceUsage(int CollectorId, string CollectorName, string InterfaceName, string? Description, long BytesIn, long BytesOut, long Packets);

public record PacketSizeUsage(string Range, long Packets);

public record ProcessUsage(string Process, long BytesIn, long BytesOut, long Packets);

public record DnsUsage(string Name, long Queries);

public record TrafficPoint(DateTime TimeUtc, long TcpBytes, long UdpBytes, long IcmpBytes, long OtherBytes);

public record FlowRow(
    DateTime TimeUtc, string SourceIp, int SourcePort, string DestinationIp, int DestinationPort,
    TransportProtocol Protocol, bool IsOutbound, long Packets, long Bytes, string? Process);

public record BandwidthNow(
    int CollectorId, string CollectorName, string InterfaceName, DateTime TimeUtc, double BitsInPerSecond, double BitsOutPerSecond);

public record BandwidthPoint(DateTime TimeUtc, double BitsInPerSecond, double BitsOutPerSecond);

public record BandwidthHistory(
    IReadOnlyList<BandwidthPoint> Points, double AverageBitsPerSecond, double PeakBitsPerSecond, int BucketSeconds);

public record ConnectionRow(
    long Id, TransportProtocol Protocol, string ClientIp, int ClientPort, string ServerIp, int ServerPort,
    ConnectionState State, DateTime FirstSeenUtc, DateTime LastSeenUtc, double DurationSeconds,
    long BytesToServer, long BytesToClient, string? Process, string? ServerName);

public record ConnectionPoint(DateTime TimeUtc, int NewConnections);

public record ConnectionFilter(
    DateTime FromUtc, DateTime ToUtc, int? CollectorId = null, string? IpAddress = null,
    int? Port = null, ConnectionState? State = null, bool OnlyOpen = false);
