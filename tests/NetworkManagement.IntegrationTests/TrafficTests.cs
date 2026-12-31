using NetworkManagement.Application.Contracts;
using NetworkManagement.Application.Traffic;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Domain.Enums;
using NetworkManagement.Infrastructure.TrafficAnalysis;

namespace NetworkManagement.IntegrationTests;

[Collection(DatabaseCollection.Name)]
public class TrafficTests(DatabaseFixture database)
{
    private static readonly CancellationToken None = CancellationToken.None;

    /// <summary>Each test uses its own day, so tests in the shared database do not mix.</summary>
    private static DateTime Day(int day) => new(2026, 3, day, 12, 0, 0, DateTimeKind.Utc);

    private static TrafficBatch Batch(
        string collector, DateTime start, long bytesIn, long bytesOut, double ms = 5000, string adapter = "eth0") => new()
        {
            BatchId = Guid.NewGuid(),
            CollectorName = collector,
            InterfaceName = adapter,
            WindowStartUtc = start,
            DurationMs = ms,
            BytesIn = bytesIn,
            BytesOut = bytesOut,
            PacketsIn = 10,
            PacketsOut = 5,
            Sizes = new PacketSizes(4, 3, 2, 6),
            Protocols = [new(TransportProtocol.Tcp, 14, bytesIn + bytesOut - 80), new(TransportProtocol.Udp, 1, 80)],
            DnsQueries = [new("example.com", 2)],
            Flows =
        [
            new("203.0.113.1", "10.0.0.5", 443, 50000, TransportProtocol.Tcp, false, 10, bytesIn, 0, 0, 0, start, start.AddSeconds(2)),
            new("10.0.0.5", "203.0.113.1", 50000, 443, TransportProtocol.Tcp, true, 4, bytesOut - 80, 1, 0, 0, start, start.AddSeconds(3)),
            new("10.0.0.5", "10.0.0.1", 53000, 53, TransportProtocol.Udp, true, 1, 80, 0, 0, 0, start, start)
        ]
        };

    private async Task<int> AddCollectorAsync(string name)
    {
        await using var db = database.CreateContext();
        var collector = new Collector { Name = name, LastSeenUtc = DateTime.UtcNow };
        db.Collectors.Add(collector);
        await db.SaveChangesAsync();
        return collector.Id;
    }

    private async Task<TrafficSnapshot?> SaveAsync(TrafficBatch batch)
    {
        await using var db = database.CreateContext();
        return await new SqlTrafficStore(db).SaveAsync(batch, None);
    }

    [Fact]
    public async Task Reports_add_up_what_was_saved()
    {
        await AddCollectorAsync("reports");
        await SaveAsync(Batch("reports", Day(1), 9000, 1080));
        await SaveAsync(Batch("reports", Day(1).AddSeconds(5), 1000, 1080));

        await using var db = database.CreateContext();
        var queries = new SqlTrafficQueries(db);
        var all = new TrafficFilter(Day(1), Day(1).AddHours(1));

        var overview = await queries.GetOverviewAsync(all, None);
        (overview.Packets, overview.Bytes, overview.BytesIn, overview.BytesOut).Should().Be((30, 12160, 10000, 2160));
        (overview.UniqueSources, overview.UniqueDestinations, overview.UniqueAddresses).Should().Be((2, 3, 3));

        // The same question answered from flows must agree.
        var tcp = await queries.GetOverviewAsync(all with { Protocol = TransportProtocol.Tcp }, None);
        (tcp.BytesIn, tcp.BytesOut).Should().Be((10000, 2000));

        (await queries.GetProtocolsAsync(all, None)).Select(p => (p.Protocol, p.Bytes))
            .Should().Equal((TransportProtocol.Tcp, 12000), (TransportProtocol.Udp, 160));
        (await queries.GetTopSourcesAsync(all, 1, None)).Should().ContainSingle()
            .Which.Should().Be(new AddressUsage("203.0.113.1", null, 20, 10000));
        (await queries.GetTopDestinationsAsync(all, 5, None)).Should().HaveCount(3);
        (await queries.GetTopPortsAsync(all, 5, None)).Select(p => (p.Port, p.LikelyService, p.Bytes))
            .Should().Equal((443, "HTTPS", 12000), (53, "DNS", 160));
        (await queries.GetTopDnsNamesAsync(all, 5, None)).Should().Equal(new DnsUsage("example.com", 4));
        (await queries.GetPacketSizesAsync(all, None)).Select(s => s.Packets).Should().Equal(8, 6, 4, 12);
        (await queries.GetInterfacesAsync(all, None)).Should().ContainSingle().Which.Packets.Should().Be(30);
        (await queries.GetHistoryAsync(all, 5, None)).Select(p => p.TcpBytes).Should().Equal(10000, 2000);
        (await queries.GetHistoryAsync(all with { Port = 53 }, 60, None)).Single().UdpBytes.Should().Be(160);

        var flows = await queries.GetFlowsAsync(all, new PageRequest(2, 4, "bytes"), None);
        (flows.TotalCount, flows.Items.Count).Should().Be((6, 2));
        flows.Items[0].TimeUtc.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public async Task A_batch_sent_twice_is_saved_once()
    {
        await AddCollectorAsync("retry");
        var batch = Batch("retry", Day(2), 1000, 500);

        (await SaveAsync(batch)).Should().NotBeNull();
        (await SaveAsync(batch)).Should().BeNull();

        await using var db = database.CreateContext();
        (await new SqlTrafficQueries(db).GetOverviewAsync(new(Day(2), Day(3)), None)).Bytes.Should().Be(1500);
    }

    [Fact]
    public async Task Bandwidth_adds_adapters_but_not_their_time()
    {
        await AddCollectorAsync("bandwidth");
        // 1,000,000 bytes in 5 s = 1.6 Mbit/s on each of two adapters, together 3.2.
        await SaveAsync(Batch("bandwidth", Day(4), 1_000_000, 80, adapter: "a"));
        await SaveAsync(Batch("bandwidth", Day(4), 1_000_000, 80, adapter: "b"));
        // A short window: the same bytes in 1 s = 8 Mbit/s.
        await SaveAsync(Batch("bandwidth", Day(4).AddSeconds(60), 1_000_000, 80, ms: 1000, adapter: "a"));

        await using var db = database.CreateContext();
        var history = await new SqlTrafficQueries(db)
            .GetBandwidthHistoryAsync(new(Day(4), Day(4).AddHours(1)), 60, None);

        history.Points.Select(p => p.BitsInPerSecond).Should().Equal(3_200_000, 8_000_000);
        history.PeakBitsPerSecond.Should().BeApproximately(8_000_640, 0.1);
    }

    [Fact]
    public async Task Connections_continue_across_batches_and_time_out()
    {
        var id = await AddCollectorAsync("connections");
        await SaveAsync(Batch("connections", Day(5), 1000, 500));
        await SaveAsync(Batch("connections", Day(5).AddSeconds(5), 1000, 500));

        await using var db = database.CreateContext();
        var queries = new SqlTrafficQueries(db);
        var filter = new ConnectionFilter(Day(5), Day(6), id);
        var page = new PageRequest(1, 10, "bytes");

        var open = await queries.GetConnectionsAsync(filter with { OnlyOpen = true }, page, None);
        open.TotalCount.Should().Be(2);
        open.Items[0].State.Should().Be(ConnectionState.Active);
        open.Items[0].ServerPort.Should().Be(443);
        (open.Items[0].BytesToClient, open.Items[0].BytesToServer).Should().Be((2000, 840));
        open.Items[0].DurationSeconds.Should().Be(8);
        open.Items[1].State.Should().Be(ConnectionState.Attempted, "the DNS server never answered");

        await new SqlTrafficStore(db).CloseIdleConnectionsAsync(Day(5).AddMinutes(5), None);
        (await queries.GetConnectionsAsync(filter with { OnlyOpen = true }, page, None)).TotalCount.Should().Be(0);
        (await queries.GetConnectionsAsync(filter with { State = ConnectionState.TimedOut }, page, None)).TotalCount.Should().Be(2);
        (await queries.GetConnectionFrequencyAsync(new(Day(5), Day(6), id), 60, None)).Single().NewConnections.Should().Be(2);
    }
}
