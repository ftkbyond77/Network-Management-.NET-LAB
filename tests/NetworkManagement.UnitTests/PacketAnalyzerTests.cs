using NetworkManagement.Application.Interfaces;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Application.Services;

namespace NetworkManagement.UnitTests;

/// <summary>Both analyzers must give the results recorded from the original v3 run.</summary>
public class PacketAnalyzerTests
{
    public static TheoryData<IPacketAnalyzer> Analyzers =>
    [
        new PacketAnalyzer(),
        new AdvancedPacketAnalyzer()
    ];

    [Theory]
    [MemberData(nameof(Analyzers))]
    public void V3_packets_give_the_recorded_baseline(IPacketAnalyzer analyzer)
    {
        var packets = SamplePackets.V3();

        packets.Should().HaveCount(10);
        analyzer.CalculateTotalTraffic(packets).Should().BeApproximately(1297, 0.0001);
        analyzer.CalculateAveragePacketSize(packets).Should().BeApproximately(129.7, 0.0001);
        analyzer.CountUniqueIPs(packets).Should().Be(5);
    }

    [Theory]
    [MemberData(nameof(Analyzers))]
    public void No_packets_gives_zero_instead_of_an_error(IPacketAnalyzer analyzer)
    {
        List<NetworkPacket> packets = [];

        analyzer.CalculateTotalTraffic(packets).Should().Be(0);
        analyzer.CalculateAveragePacketSize(packets).Should().Be(0);
        analyzer.CountUniqueIPs(packets).Should().Be(0);
    }
}
