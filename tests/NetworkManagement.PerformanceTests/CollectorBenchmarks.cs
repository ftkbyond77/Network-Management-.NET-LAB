using System.Net;
using System.Net.NetworkInformation;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using NetworkManagement.Application.Collection;
using NetworkManagement.Application.Contracts;
using NetworkManagement.Domain.Enums;
using NetworkManagement.Infrastructure.NetworkCollectors.PacketCapture;
using PacketDotNet;

BenchmarkRunner.Run<CollectorBenchmarks>(args: args);

/// <summary>
/// The code that runs for every captured packet. A full gigabit link carries
/// about 81,000 large packets per second, so each packet may take 12 µs at most.
/// Run: dotnet run -c Release --project tests/NetworkManagement.PerformanceTests -- --job short
/// </summary>
[MemoryDiagnoser]
public class CollectorBenchmarks
{
    private const int Packets = 10_000;
    private static readonly DateTime Now = DateTime.UtcNow;

    private byte[] _frame = [];
    private CapturedPacket[] _packets = [];

    [GlobalSetup]
    public void Setup()
    {
        var mac = PhysicalAddress.Parse("02-00-00-00-00-01");
        var tcp = new TcpPacket(50000, 443) { PayloadData = new byte[1400] };
        var ip = new IPv4Packet(IPAddress.Parse("192.168.1.10"), IPAddress.Parse("203.0.113.5")) { PayloadPacket = tcp };
        _frame = new EthernetPacket(mac, mac, EthernetType.IPv4) { PayloadPacket = ip }.Bytes;

        // 500 conversations, each packet with its own address objects as in a real capture.
        _packets = Enumerable.Range(0, Packets).Select(i => new CapturedPacket(
            Now, new IPAddress([10, 0, (byte)(i % 500 / 250), (byte)(i % 250)]), new IPAddress([203, 0, 113, 5]),
            TransportProtocol.Tcp, 40000 + i % 500, 443, 1400, TcpFlags.Ack)).ToArray();
    }

    [Benchmark]
    public CapturedPacket? ParseOnePacket() => PacketParser.Parse(LinkLayers.Ethernet, _frame, _frame.Length, Now);

    [Benchmark(OperationsPerInvoke = Packets)]
    public TrafficBatch AggregateOnePacket()
    {
        var aggregator = new FlowAggregator(2000);
        foreach (var packet in _packets) aggregator.Add(packet);
        return aggregator.TakeBatch("benchmark", "eth0", Now, TimeSpan.FromSeconds(5), 0);
    }
}
