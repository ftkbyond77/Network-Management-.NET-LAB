using NetworkManagement.Domain.Entities;

namespace NetworkManagement.UnitTests;

/// <summary>The ten packets used by NETWORK ANALYTICS v3 (commit 3e98c73).</summary>
internal static class SamplePackets
{
    public static List<NetworkPacket> V3() =>
    [
        new TcpPacket("192.168.1.10", 120, 50000, 443, "SYN"),
        new UdpPacket("192.168.1.15", 12, 53000, 53),
        new TcpPacket("192.168.1.20", 250, 50001, 80, "ACK"),
        new UdpPacket("192.168.1.30", 80, 53001, 443),
        new TcpPacket("192.168.1.10", 300, 50002, 443, "PSH"),
        new TcpPacket("192.168.1.20", 170, 50003, 443, "ACK"),
        new IcmpPacket("192.168.1.40", 20, "Echo Request", 0),
        new UdpPacket("192.168.1.15", 45, 53002, 53),
        new TcpPacket("192.168.1.30", 210, 50004, 80, "ACK"),
        new UdpPacket("192.168.1.10", 90, 53003, 53)
    ];
}
