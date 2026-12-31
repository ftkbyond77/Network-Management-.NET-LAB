namespace NetworkManagement.Domain.Entities;

public class AuditLog
{
    public long Id { get; set; }
    public DateTime TimeUtc { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public string? IpAddress { get; set; }
    public bool Success { get; set; }
}
