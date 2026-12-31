using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Domain.Entities;

public class SecurityTest
{
    public int Id { get; set; }
    public SecurityTestType Type { get; set; }
    public string TargetName { get; set; } = string.Empty;

    /// <summary>The address that was really tested.</summary>
    public string? TargetAddress { get; set; }
    public SecurityTestStatus Status { get; set; }
    public string RequestedBy { get; set; } = string.Empty;
    public DateTime CreatedUtc { get; set; }
    public DateTime? StartedUtc { get; set; }
    public DateTime? FinishedUtc { get; set; }
    public string? Summary { get; set; }
    public List<SecurityTestResult> Results { get; set; } = [];
}

public class SecurityTestResult
{
    public long Id { get; set; }
    public int SecurityTestId { get; set; }
    public DateTime TimeUtc { get; set; }
    public string Step { get; set; } = string.Empty;
    public bool Success { get; set; }
    public double? DurationMs { get; set; }
    public string Detail { get; set; } = string.Empty;

    /// <summary>What the result means, or how to improve it.</summary>
    public string? Advice { get; set; }
}
