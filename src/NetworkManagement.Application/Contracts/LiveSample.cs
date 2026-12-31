using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Application.Contracts;

/// <summary>
/// One second of traffic for open dashboards. It is shown and forgotten; the
/// database gets the larger <see cref="TrafficBatch"/> instead.
/// </summary>
public record LiveSample
{
    public required string CollectorName { get; init; }
    public required string InterfaceName { get; init; }
    public required DateTime TimeUtc { get; init; }
    public required double DurationMs { get; init; }
    public long BytesIn { get; init; }
    public long BytesOut { get; init; }
    public long Packets { get; init; }
    public long TcpBytes { get; init; }
    public long UdpBytes { get; init; }
    public long IcmpBytes { get; init; }
    public long OtherBytes { get; init; }
    public int ActiveFlows { get; init; }

    /// <summary>The flows with the most bytes.</summary>
    public IReadOnlyList<LiveFlow> TopFlows { get; init; } = [];

    /// <summary>The newest packets, headers only.</summary>
    public IReadOnlyList<LivePacket> LastPackets { get; init; } = [];

    public static LiveSample From(TrafficBatch batch, IReadOnlyList<LivePacket> packets)
    {
        return new LiveSample
        {
            CollectorName = batch.CollectorName,
            InterfaceName = batch.InterfaceName,
            TimeUtc = batch.WindowStartUtc,
            DurationMs = batch.DurationMs,
            BytesIn = batch.BytesIn,
            BytesOut = batch.BytesOut,
            Packets = batch.PacketsIn + batch.PacketsOut,
            TcpBytes = Bytes(TransportProtocol.Tcp),
            UdpBytes = Bytes(TransportProtocol.Udp),
            IcmpBytes = Bytes(TransportProtocol.Icmp),
            OtherBytes = Bytes(TransportProtocol.Other),
            ActiveFlows = batch.Flows.Count + batch.FlowsOmitted,
            TopFlows = batch.Flows.OrderByDescending(f => f.Bytes).Take(12)
                .Select(f => new LiveFlow(
                    f.SourceIp, f.SourcePort, f.DestinationIp, f.DestinationPort, f.Protocol, f.IsOutbound,
                    f.Packets, f.Bytes, f.Process, f.RemoteName))
                .ToList(),
            LastPackets = packets
        };

        long Bytes(TransportProtocol protocol) => batch.Protocols.FirstOrDefault(p => p.Protocol == protocol)?.Bytes ?? 0;
    }
}

public record LiveFlow(
    string SourceIp, int SourcePort, string DestinationIp, int DestinationPort, TransportProtocol Protocol,
    bool IsOutbound, long Packets, long Bytes, string? Process, string? RemoteName);

/// <param name="Info">TCP flags or the DNS name that was asked for.</param>
public record LivePacket(
    DateTime TimeUtc, string SourceIp, int SourcePort, string DestinationIp, int DestinationPort,
    TransportProtocol Protocol, int Length, string? Info);
