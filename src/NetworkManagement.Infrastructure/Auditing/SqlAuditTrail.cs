using Microsoft.EntityFrameworkCore;
using NetworkManagement.Application.Auditing;
using NetworkManagement.Application.Traffic;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Infrastructure.Persistence;

namespace NetworkManagement.Infrastructure.Auditing;

public class SqlAuditTrail(PlatformDbContext db) : IAuditTrail
{
    public async Task WriteAsync(
        string userName, string action, string detail, string? ipAddress, bool success, CancellationToken cancellationToken)
    {
        db.AuditLogs.Add(new AuditLog
        {
            TimeUtc = DateTime.UtcNow,
            UserName = Shorten(userName, 50),
            Action = action,
            Detail = Shorten(detail, 500),
            IpAddress = ipAddress,
            Success = success
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<PagedResult<AuditEntry>> GetAsync(PageRequest page, CancellationToken cancellationToken) =>
        new(
            await db.AuditLogs.AsNoTracking()
                .OrderByDescending(a => a.Id)
                .Skip((page.Page - 1) * page.PageSize).Take(page.PageSize)
                .Select(a => new AuditEntry(a.TimeUtc, a.UserName, a.Action, a.Detail, a.IpAddress, a.Success))
                .ToListAsync(cancellationToken),
            page.Page, page.PageSize, await db.AuditLogs.LongCountAsync(cancellationToken));

    private static string Shorten(string text, int length) => text.Length <= length ? text : text[..length];
}
