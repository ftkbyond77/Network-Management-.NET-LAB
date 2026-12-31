using System.Net;
using NetworkManagement.Application.Collection;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.UnitTests;

public class FlowAggregatorTests
{
    private static readonly DateTime Now = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly IPAddress Me = IPAddress.Parse("192.168.1.10");
    private static readonly IPAddress Server = IPAddress.Parse("203.0.113.5");

    private static CapturedPacket Out(int length, TcpFlags flags = TcpFlags.Ack, int port = 50000) =>
        new(Now, Me, Server, TransportProtocol.Tcp, port, 443, length, flags);

    private static CapturedPacket In(int length, TcpFlags flags = TcpFlags.Ack) =>
        new(Now.AddSeconds(1), Server, Me, TransportProtocol.Tcp, 443, 50000, length, flags);

    private static FlowAggregator Create(int maxFlows = 100) =>
        new(maxFlows) { LocalAddresses = new HashSet<IPAddress> { Me } };

    [Fact]
    public void Packets_are_summed_by_direction_and_flow()
    {
        var aggregator = Create();
        aggregator.Add(Out(60, TcpFlags.Syn));
        aggregator.Add(In(60, TcpFlags.Syn | TcpFlags.Ack));
        aggregator.Add(Out(500));
        aggregator.Add(In(1514));
        aggregator.Add(In(1514, TcpFlags.Fin | TcpFlags.Ack));

        var batch = aggregator.TakeBatch("pc", "eth0", Now, TimeSpan.FromSeconds(5), dropped: 3);

        batch.BytesOut.Should().Be(560);
        batch.BytesIn.Should().Be(3088);
        (batch.PacketsOut, batch.PacketsIn, batch.PacketsDropped).Should().Be((2, 3, 3));
        batch.DurationMs.Should().Be(5000);
        batch.Sizes.Should().Be(new Application.Contracts.PacketSizes(2, 1, 0, 2));
        batch.Protocols.Should().ContainSingle().Which.Bytes.Should().Be(3648);

        batch.Flows.Should().HaveCount(2);
        var outbound = batch.Flows.Single(f => f.IsOutbound);
        (outbound.SynCount, outbound.FinCount, outbound.Packets).Should().Be((1, 0, 2));
        // The SYN+ACK reply is not a new attempt.
        batch.Flows.Single(f => !f.IsOutbound).SynCount.Should().Be(0);
    }

    [Fact]
    public void Taking_a_batch_starts_from_zero()
    {
        var aggregator = Create();
        aggregator.Add(Out(60));
        var first = aggregator.TakeBatch("pc", "eth0", Now, TimeSpan.FromSeconds(5), 0);
        var second = aggregator.TakeBatch("pc", "eth0", Now, TimeSpan.FromSeconds(5), 0);

        first.Flows.Should().HaveCount(1, "a later reset must not empty a batch already taken");
        second.BytesOut.Should().Be(0);
        second.Flows.Should().BeEmpty();
        second.BatchId.Should().NotBe(first.BatchId);
    }

    [Fact]
    public void Memory_stays_bounded_but_totals_stay_correct()
    {
        var aggregator = Create(maxFlows: 10);
        for (var port = 1; port <= 1000; port++)
            aggregator.Add(Out(100, port: port));

        var batch = aggregator.TakeBatch("pc", "eth0", Now, TimeSpan.FromSeconds(5), 0);

        batch.Flows.Should().HaveCount(10);
        batch.FlowsOmitted.Should().Be(990);
        batch.BytesOut.Should().Be(100_000);
    }

    private sealed class OneProgram : IProcessLookup
    {
        public void Refresh() { }
        public string? Find(TransportProtocol protocol, int localPort) => localPort == 50000 ? "browser" : null;
    }

    [Fact]
    public void Flows_know_the_program_and_the_name_of_the_other_side()
    {
        var aggregator = new FlowAggregator(10, processes: new OneProgram()) { LocalAddresses = new HashSet<IPAddress> { Me } };
        aggregator.Add(new(Now, Me, Me, TransportProtocol.Udp, 53, 5000, 100, DnsAnswer: new("example.com", [Server])));
        aggregator.Add(Out(100));
        aggregator.Add(In(100));

        aggregator.TakeBatch("pc", "eth0", Now, TimeSpan.FromSeconds(1), 0).Flows.Where(f => f.Protocol == TransportProtocol.Tcp)
            .Should().HaveCount(2).And.OnlyContain(f => f.Process == "browser" && f.RemoteName == "example.com");
    }

    [Fact]
    public void Dns_names_are_counted_without_case()
    {
        var aggregator = Create();
        foreach (var name in new[] { "Example.com", "example.com", "other.test" })
            aggregator.Add(new(Now, Me, Server, TransportProtocol.Udp, 5000, 53, 80, DnsQuery: name));

        aggregator.TakeBatch("pc", "eth0", Now, TimeSpan.FromSeconds(5), 0)
            .DnsQueries.Should().HaveCount(2).And.Contain(q => q.Count == 2);
    }
}
