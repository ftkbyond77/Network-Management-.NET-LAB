using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Domain.Entities;

/// <summary>Something unusual that a person should look at. It is not proof of an attack.</summary>
public class AnomalyEvent
{
    public long Id { get; set; }
    public int CollectorId { get; set; }
    public DateTime TimeUtc { get; set; }
    public AnomalyType Type { get; set; }
    public AnomalySeverity Severity { get; set; }
    public string? SourceIp { get; set; }
    public string? TargetIp { get; set; }
    public string Explanation { get; set; } = string.Empty;
    public string Metric { get; set; } = string.Empty;
    public double Value { get; set; }
    public double Threshold { get; set; }

    /// <summary>0 to 1. Null for fixed limits, where a probability has no meaning.</summary>
    public double? Confidence { get; set; }
    public string? AcknowledgedBy { get; set; }
    public DateTime? AcknowledgedUtc { get; set; }
}
