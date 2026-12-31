using System.Diagnostics.Metrics;
using NetworkManagement.Application.Contracts;
using NetworkManagement.Domain.Entities;

namespace NetworkManagement.Application.Observability;

/// <summary>
/// Numbers about the platform for a monitoring system. IP addresses must never
/// become tags: every new value would create another time series.
/// </summary>
public sealed class PlatformMetrics
{
    public const string MeterName = "NetworkManagement";

    private readonly Counter<long> _batches;
    private readonly Counter<long> _packets;
    private readonly Counter<long> _dropped;
    private readonly Counter<long> _bytes;
    private readonly Counter<long> _anomalies;
    private readonly Counter<long> _tests;

    public PlatformMetrics(IMeterFactory factory)
    {
        var meter = factory.Create(MeterName);
        _batches = meter.CreateCounter<long>("netmgmt.ingest.batches", description: "Traffic batches stored");
        _packets = meter.CreateCounter<long>("netmgmt.ingest.packets", description: "Packets in stored batches");
        _dropped = meter.CreateCounter<long>("netmgmt.ingest.packets_dropped", description: "Packets collectors could not keep up with");
        _bytes = meter.CreateCounter<long>("netmgmt.traffic", "By", "Network traffic seen by collectors");
        _anomalies = meter.CreateCounter<long>("netmgmt.anomalies", description: "Anomalies found");
        _tests = meter.CreateCounter<long>("netmgmt.security_tests", description: "Security tests finished");
    }

    public void BatchSaved(TrafficBatch batch)
    {
        var collector = new KeyValuePair<string, object?>("collector", batch.CollectorName);
        _batches.Add(1, collector);
        _packets.Add(batch.PacketsIn + batch.PacketsOut, collector);
        _dropped.Add(batch.PacketsDropped, collector);
        _bytes.Add(batch.BytesIn, collector, new("direction", "in"));
        _bytes.Add(batch.BytesOut, collector, new("direction", "out"));
    }

    public void AnomalyFound(AnomalyEvent anomaly) =>
        _anomalies.Add(1, new("type", anomaly.Type.ToString()), new("severity", anomaly.Severity.ToString()));

    public void TestFinished(SecurityTest test) =>
        _tests.Add(1, new("type", test.Type.ToString()), new("status", test.Status.ToString()));
}
