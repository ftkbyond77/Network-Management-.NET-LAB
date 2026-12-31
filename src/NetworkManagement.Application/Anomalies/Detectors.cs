using NetworkManagement.Application.Traffic;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Application.Anomalies;

/// <summary>Compares the newest measurement with the average and spread of the baseline.</summary>
public class TrafficSpikeDetector : IAnomalyDetector
{
    public IEnumerable<Finding> Detect(AnalysisWindow window)
    {
        if (window.Current.Count == 0 || window.Baseline.Count < window.Options.MinimumBaselineSamples)
            yield break;

        var baseline = window.Baseline.Select(Mbps).ToList();
        var average = baseline.Average();
        var deviation = Math.Sqrt(baseline.Average(v => (v - average) * (v - average)));
        var highest = window.Current.Max(Mbps);

        // Very steady traffic has almost no spread, and then any change would
        // look extreme. The minimum keeps small changes quiet.
        var limit = Math.Max(
            average + window.Options.SpikeDeviations * Math.Max(deviation, average * 0.1),
            window.Options.SpikeMinimumMbps);

        if (highest <= limit)
            yield break;

        var distance = (highest - average) / Math.Max(deviation, Math.Max(average * 0.1, 0.01));

        yield return new Finding(
            AnomalyType.TrafficSpike,
            distance > window.Options.SpikeDeviations * 3 ? AnomalySeverity.High : AnomalySeverity.Medium,
            null, null,
            $"Traffic reached {highest:F1} Mbit/s. The recent average is {average:F1} Mbit/s. "
            + "A large download, a backup or an update can also cause this.",
            "Mbit/s", highest, limit,
            Math.Round(Math.Min(0.95, distance / (distance + window.Options.SpikeDeviations)), 2));
    }

    private static double Mbps(TrafficSnapshot s) =>
        BandwidthCalculator.BitsPerSecond(s.BytesIn + s.BytesOut, s.DurationMs) / 1_000_000;
}

/// <summary>A fixed limit on the average of the last minute.</summary>
public class HighBandwidthDetector : IAnomalyDetector
{
    public IEnumerable<Finding> Detect(AnalysisWindow window)
    {
        var mbps = BandwidthCalculator.BitsPerSecond(
            window.Current.Sum(s => s.BytesIn + s.BytesOut), window.Current.Sum(s => s.DurationMs)) / 1_000_000;

        if (mbps > window.Options.BandwidthLimitMbps)
            yield return new Finding(
                AnomalyType.HighBandwidth, AnomalySeverity.Medium, null, null,
                $"The last minute averaged {mbps:F1} Mbit/s, above the limit of {window.Options.BandwidthLimitMbps:F0} Mbit/s.",
                "Mbit/s", mbps, window.Options.BandwidthLimitMbps);
    }
}

/// <summary>One source trying many ports of one target.</summary>
public class PortScanDetector : IAnomalyDetector
{
    public IEnumerable<Finding> Detect(AnalysisWindow window) =>
        from flow in window.TcpFlows
        where flow.SynCount > 0
        group flow.DestinationPort by new { flow.SourceIp, flow.DestinationIp } into ports
        let count = ports.Distinct().Count()
        where count >= window.Options.PortScanPorts
        select new Finding(
            AnomalyType.PortScan, AnomalySeverity.High, ports.Key.SourceIp, ports.Key.DestinationIp,
            $"{ports.Key.SourceIp} tried {count} different ports on {ports.Key.DestinationIp} within a minute. "
            + "This looks like a port scan. An inventory or monitoring tool can behave the same way.",
            "ports per minute", count, window.Options.PortScanPorts,
            Math.Round(Math.Min(0.95, 0.5 + 0.1 * count / window.Options.PortScanPorts), 2));
}

/// <summary>One source opening very many connections.</summary>
public class ConnectionFrequencyDetector : IAnomalyDetector
{
    public IEnumerable<Finding> Detect(AnalysisWindow window) =>
        from flow in window.TcpFlows
        group flow.SynCount by flow.SourceIp into source
        let count = source.Sum()
        where count >= window.Options.ConnectionsPerMinute
        select new Finding(
            AnomalyType.ConnectionFrequency, AnomalySeverity.Medium, source.Key, null,
            $"{source.Key} tried to open {count} connections within a minute. The limit is {window.Options.ConnectionsPerMinute}.",
            "connections per minute", count, window.Options.ConnectionsPerMinute);
}

/// <summary>Repeated attempts to reach a service that never answers.</summary>
public class UnansweredConnectionsDetector : IAnomalyDetector
{
    public IEnumerable<Finding> Detect(AnalysisWindow window)
    {
        var answers = window.TcpFlows
            .Select(f => (f.SourceIp, f.SourcePort, f.DestinationIp, f.DestinationPort))
            .ToHashSet();

        return
            from flow in window.TcpFlows
            where flow.SynCount > 0
                  && !answers.Contains((flow.DestinationIp, flow.DestinationPort, flow.SourceIp, flow.SourcePort))
            group flow.SynCount by new { flow.SourceIp, flow.DestinationIp, flow.DestinationPort } into attempts
            let count = attempts.Sum()
            where count >= window.Options.UnansweredPerMinute
            select new Finding(
                AnomalyType.UnansweredConnections, AnomalySeverity.Low, attempts.Key.SourceIp, attempts.Key.DestinationIp,
                $"{attempts.Key.SourceIp} tried port {attempts.Key.DestinationPort} on {attempts.Key.DestinationIp} "
                + $"{count} times within a minute and got no answer. The service may be down or blocked by a firewall.",
                "unanswered attempts per minute", count, window.Options.UnansweredPerMinute);
    }
}

/// <summary>A protocol whose share of the packets changed a lot.</summary>
public class ProtocolDistributionDetector : IAnomalyDetector
{
    private const long MinimumPackets = 500;

    private static readonly (string Name, Func<TrafficSnapshot, long> Packets)[] Protocols =
    [
        ("UDP", s => s.UdpPackets), ("ICMP", s => s.IcmpPackets), ("Other protocols", s => s.OtherPackets)
    ];

    public IEnumerable<Finding> Detect(AnalysisWindow window)
    {
        if (window.Baseline.Count < window.Options.MinimumBaselineSamples
            || Total(window.Current) < MinimumPackets || Total(window.Baseline) < MinimumPackets)
            yield break;

        foreach (var (name, packets) in Protocols)
        {
            var now = 100.0 * window.Current.Sum(packets) / Total(window.Current);
            var before = 100.0 * window.Baseline.Sum(packets) / Total(window.Baseline);

            if (now - before >= window.Options.ProtocolShareChange)
                yield return new Finding(
                    AnomalyType.ProtocolDistribution, AnomalySeverity.Low, null, null,
                    $"{name} is now {now:F0}% of all packets. It is normally {before:F0}%. "
                    + "Video calls and streaming can cause this for UDP.",
                    "% of packets", now, before + window.Options.ProtocolShareChange);
        }
    }

    private static long Total(IReadOnlyList<TrafficSnapshot> snapshots) =>
        snapshots.Sum(s => s.PacketsIn + s.PacketsOut);
}
