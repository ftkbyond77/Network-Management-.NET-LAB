namespace NetworkManagement.Domain.Entities;

/// <summary>Totals for one adapter in one time window. Small, so it can be kept for long.</summary>
public class TrafficSnapshot
{
    public long Id { get; set; }
    public Guid BatchId { get; set; }
    public int CollectorId { get; set; }
    public string InterfaceName { get; set; } = string.Empty;
    public DateTime TimeUtc { get; set; }
    public double DurationMs { get; set; }
    public long BytesIn { get; set; }
    public long BytesOut { get; set; }
    public long PacketsIn { get; set; }
    public long PacketsOut { get; set; }
    public long PacketsDropped { get; set; }
    public long TcpBytes { get; set; }
    public long UdpBytes { get; set; }
    public long IcmpBytes { get; set; }
    public long OtherBytes { get; set; }
    public long TcpPackets { get; set; }
    public long UdpPackets { get; set; }
    public long IcmpPackets { get; set; }
    public long OtherPackets { get; set; }
    public long SizeUpTo127 { get; set; }
    public long SizeUpTo511 { get; set; }
    public long SizeUpTo1023 { get; set; }
    public long SizeLarger { get; set; }
}
