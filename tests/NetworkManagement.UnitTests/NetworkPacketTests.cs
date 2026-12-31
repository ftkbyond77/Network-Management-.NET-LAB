using NetworkManagement.Domain.Entities;

namespace NetworkManagement.UnitTests;

public class NetworkPacketTests
{
    [Fact]
    public void Tcp_packet_describes_itself()
    {
        var packet = new TcpPacket("10.0.0.1", 1.5, 50000, 443, "SYN");

        packet.Protocol.Should().Be("TCP");
        packet.GetPacketInfo().Should().Be("TCP | 10.0.0.1 | 50000 -> 443 | SYN");
    }

    [Fact]
    public void Udp_packet_describes_itself()
    {
        var packet = new UdpPacket("10.0.0.1", 1.5, 53000, 53);

        packet.Protocol.Should().Be("UDP");
        packet.GetPacketInfo().Should().Be("UDP | 10.0.0.1 | 53000 -> 53");
    }

    [Fact]
    public void Icmp_packet_describes_itself()
    {
        var packet = new IcmpPacket("10.0.0.1", 1.5, "Echo Request", 0);

        packet.Protocol.Should().Be("ICMP");
        packet.GetPacketInfo().Should().Be("ICMP | 10.0.0.1 | Type: Echo Request | Code: 0");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Source_ip_is_required(string sourceIp)
    {
        var create = () => new UdpPacket(sourceIp, 1, 1, 1);

        create.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Size_cannot_be_negative()
    {
        var create = () => new UdpPacket("10.0.0.1", -1, 1, 1);

        create.Should().Throw<ArgumentOutOfRangeException>();
    }
}
