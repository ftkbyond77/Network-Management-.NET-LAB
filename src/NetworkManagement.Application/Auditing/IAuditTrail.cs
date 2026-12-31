using NetworkManagement.Application.Traffic;

namespace NetworkManagement.Application.Auditing;

public record AuditEntry(DateTime TimeUtc, string UserName, string Action, string Detail, string? IpAddress, bool Success);

public interface IAuditTrail
{
    Task WriteAsync(
        string userName, string action, string detail, string? ipAddress, bool success, CancellationToken cancellationToken);

    Task<PagedResult<AuditEntry>> GetAsync(PageRequest page, CancellationToken cancellationToken);
}
