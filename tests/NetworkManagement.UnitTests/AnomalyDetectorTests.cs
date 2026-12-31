using System.Net;
using NetworkManagement.Application.Anomalies;
using NetworkManagement.Application.Collection;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.UnitTests;

public class AnomalyDetectorTests
{
    private static readonly AnomalyDetectionOptions Options = new();

    /// <summary>A 5 second window. 625,000 bytes in 5 s is 1 Mbit/s.</summary>
    private static TrafficSnapshot Mbps(double mbps, long tcp = 900, long udp = 100) => new()
    {
        BytesIn = (long)(mbps * 625_000),
        DurationMs = 5000,
        TcpPackets = tcp,
        UdpPackets = udp,
        PacketsIn = tcp + udp
    };

    private static List<TrafficSnapshot> Normal(double mbps, int count = 60) =>
        Enumerable.Range(0, count).Select(i => Mbps(mbps * (0.8 + 0.1 * (i % 5)))).ToList();

    private static AnalysisWindow Window(
        List<TrafficSnapshot>? current = null, List<TrafficSnapshot>? baseline = null, List<TcpFlow>? flows = null) =>
        new(current ?? [Mbps(10)], baseline ?? Normal(10), flows ?? [], Options);

    private static TcpFlow Attempt(string from, string to, int port, int fromPort = 40000, int syn = 1) =>
        new(from, to, fromPort, port, syn);

    [Fact]
    public void A_spike_far_above_normal_is_reported()
    {
        var finding = new TrafficSpikeDetector().Detect(Window([Mbps(80)])).Should().ContainSingle().Subject;

        finding.Value.Should().BeApproximately(80, 0.1);
        finding.Value.Should().BeGreaterThan(finding.Threshold);
        finding.Confidence.Should().BeInRange(0.5, 0.95, "statistics never prove an attack");
    }

    [Fact]
    public void Normal_variation_small_traffic_and_short_history_are_quiet()
    {
        var detector = new TrafficSpikeDetector();

        detector.Detect(Window([Mbps(13)])).Should().BeEmpty("it is within the normal range");
        detector.Detect(Window([Mbps(4)], Normal(0.1))).Should().BeEmpty("it is below the minimum");
        detector.Detect(Window([Mbps(80)], Normal(10, count: 10))).Should().BeEmpty("there is too little history");
        detector.Detect(Window([])).Should().BeEmpty();
    }

    [Fact]
    public void The_bandwidth_limit_uses_the_average_of_the_window()
    {
        new HighBandwidthDetector().Detect(Window([Mbps(500), Mbps(10), Mbps(10)])).Should().BeEmpty();
        new HighBandwidthDetector().Detect(Window([Mbps(300), Mbps(250)])).Should().ContainSingle();
    }

    [Fact]
    public void Many_ports_on_one_target_is_a_scan_but_many_connections_to_one_port_is_not()
    {
        var scan = Enumerable.Range(1, 25).Select(port => Attempt("10.0.0.66", "10.0.0.1", port)).ToList();
        var browsing = Enumerable.Range(1, 60).Select(i => Attempt("10.0.0.5", "203.0.113.1", 443, 50000 + i)).ToList();

        new PortScanDetector().Detect(Window(flows: [.. scan, .. browsing])).Should().ContainSingle()
            .Which.Should().Match<Finding>(f => f.SourceIp == "10.0.0.66" && f.Value == 25 && f.Severity == AnomalySeverity.High);
    }

    [Fact]
    public void A_scan_is_found_from_its_packets()
    {
        var aggregator = new FlowAggregator(5000) { LocalAddresses = new HashSet<IPAddress>() };
        for (var port = 1; port <= 120; port++)
            aggregator.Add(new CapturedPacket(
                DateTime.UtcNow, IPAddress.Parse("10.0.0.66"), IPAddress.Parse("10.0.0.1"),
                TransportProtocol.Tcp, 40000, port, 60, TcpFlags.Syn));
        var flows = aggregator.TakeBatch("s", "s", DateTime.UtcNow, TimeSpan.FromSeconds(5), 0).Flows
            .Select(f => new TcpFlow(f.SourceIp, f.DestinationIp, f.SourcePort, f.DestinationPort, f.SynCount)).ToList();

        new PortScanDetector().Detect(Window(flows: flows)).Should().ContainSingle().Which.Value.Should().Be(120);
    }

    [Fact]
    public void Only_attempts_without_an_answer_count_as_unanswered()
    {
        var silent = Enumerable.Range(1, 20).Select(i => Attempt("10.0.0.5", "10.0.0.9", 8443, 50000 + i)).ToList();
        var answered = Enumerable.Range(1, 20).SelectMany(i => new[]
        {
            Attempt("10.0.0.5", "10.0.0.8", 443, 51000 + i),
            new TcpFlow("10.0.0.8", "10.0.0.5", 443, 51000 + i, 0)
        });

        new UnansweredConnectionsDetector().Detect(Window(flows: [.. silent, .. answered])).Should().ContainSingle()
            .Which.TargetIp.Should().Be("10.0.0.9");
    }

    [Fact]
    public void Too_many_connections_from_one_source_are_reported()
    {
        new ConnectionFrequencyDetector().Detect(Window(flows: [Attempt("10.0.0.5", "10.0.0.1", 80, syn: 399)])).Should().BeEmpty();
        new ConnectionFrequencyDetector().Detect(Window(flows: [Attempt("10.0.0.5", "10.0.0.1", 80, syn: 400)])).Should().ContainSingle();
    }

    [Fact]
    public void A_large_change_in_protocols_is_reported()
    {
        new ProtocolDistributionDetector().Detect(Window([Mbps(10, tcp: 300, udp: 700)])).Should().ContainSingle()
            .Which.Explanation.Should().Contain("UDP").And.Contain("70%").And.Contain("10%");
        new ProtocolDistributionDetector().Detect(Window([Mbps(10, tcp: 700, udp: 300)])).Should().BeEmpty();
    }
}
