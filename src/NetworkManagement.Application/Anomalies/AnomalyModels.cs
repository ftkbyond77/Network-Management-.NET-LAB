using Microsoft.Extensions.Options;
using NetworkManagement.Application.Traffic;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Application.Anomalies;

public class AnomalyDetectionOptions
{
    public const string SectionName = "AnomalyDetection";

    public bool Enabled { get; set; } = true;
    public int IntervalSeconds { get; set; } = 15;

    /// <summary>How long the same finding stays quiet after it was reported.</summary>
    public int CooldownMinutes { get; set; } = 10;

    /// <summary>History that defines "normal".</summary>
    public int BaselineMinutes { get; set; } = 30;
    public int MinimumBaselineSamples { get; set; } = 24;

    /// <summary>Standard deviations above the average.</summary>
    public double SpikeDeviations { get; set; } = 4;
    public double SpikeMinimumMbps { get; set; } = 5;
    public double BandwidthLimitMbps { get; set; } = 200;
    public int PortScanPorts { get; set; } = 20;
    public int ConnectionsPerMinute { get; set; } = 400;
    public int UnansweredPerMinute { get; set; } = 15;

    /// <summary>Change in a protocol's share of packets, in percentage points.</summary>
    public double ProtocolShareChange { get; set; } = 45;
}

public class AnomalyDetectionOptionsValidator : IValidateOptions<AnomalyDetectionOptions>
{
    public ValidateOptionsResult Validate(string? name, AnomalyDetectionOptions o) =>
        o is
        {
            IntervalSeconds: >= 5 and <= 3600, CooldownMinutes: >= 1, BaselineMinutes: >= 5 and <= 1440,
            MinimumBaselineSamples: >= 5, SpikeDeviations: >= 1, SpikeMinimumMbps: >= 0, BandwidthLimitMbps: > 0,
            PortScanPorts: >= 5, ConnectionsPerMinute: >= 10, UnansweredPerMinute: >= 5,
            ProtocolShareChange: >= 5 and <= 100
        }
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail("AnomalyDetection has a value outside its allowed range. See docs/configuration.md.");
}

/// <summary>TCP flow totals of the last minute.</summary>
public record TcpFlow(string SourceIp, string DestinationIp, int SourcePort, int DestinationPort, int SynCount);

/// <summary>What the detectors look at: the last minute, and the time before it.</summary>
public record AnalysisWindow(
    IReadOnlyList<TrafficSnapshot> Current,
    IReadOnlyList<TrafficSnapshot> Baseline,
    IReadOnlyList<TcpFlow> TcpFlows,
    AnomalyDetectionOptions Options);

public record Finding(
    AnomalyType Type, AnomalySeverity Severity, string? SourceIp, string? TargetIp,
    string Explanation, string Metric, double Value, double Threshold, double? Confidence = null);

/// <summary>Looks for one kind of anomaly. A machine learning model could be added the same way.</summary>
public interface IAnomalyDetector
{
    IEnumerable<Finding> Detect(AnalysisWindow window);
}

public record AnomalyFilter(DateTime SinceUtc, AnomalySeverity? Severity, AnomalyType? Type, bool OnlyOpen, int? CollectorId = null);

public interface IAnomalyService
{
    /// <summary>Runs all detectors and stores new findings.</summary>
    Task<List<AnomalyEvent>> AnalyzeAsync(CancellationToken cancellationToken);

    Task<PagedResult<AnomalyEvent>> GetAsync(AnomalyFilter filter, PageRequest page, CancellationToken cancellationToken);
    Task<AnomalyEvent> GetByIdAsync(long id, CancellationToken cancellationToken);
    Task<AnomalyEvent> AcknowledgeAsync(long id, string userName, CancellationToken cancellationToken);
    Task<int> CountOpenAsync(CancellationToken cancellationToken);
}
