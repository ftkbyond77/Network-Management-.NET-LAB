using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NetworkManagement.API.Extensions;
using NetworkManagement.Application.Traffic;
using NetworkManagement.Infrastructure.Persistence;

namespace NetworkManagement.API.BackgroundServices;

/// <summary>Closes idle connections and deletes data older than the retention settings.</summary>
public class DataMaintenance(
    IServiceScopeFactory scopes, IOptions<DataRetentionOptions> options, ILogger<DataMaintenance> logger)
    : PeriodicService(scopes, logger, TimeSpan.FromSeconds(30))
{
    private const int BatchSize = 5000;
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromHours(1);
    private DateTime _nextCleanup = DateTime.MinValue;

    protected override async Task RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var now = DateTime.UtcNow;

        await services.GetRequiredService<ITrafficStore>()
            .CloseIdleConnectionsAsync(now.AddSeconds(-settings.IdleConnectionSeconds), cancellationToken);

        if (now < _nextCleanup)
            return;

        var db = services.GetRequiredService<PlatformDbContext>();
        var flowLimit = now.AddDays(-settings.FlowDays);
        var snapshotLimit = now.AddDays(-settings.SnapshotDays);
        var historyLimit = now.AddDays(-settings.HistoryDays);
        var auditLimit = now.AddDays(-settings.AuditDays);

        var deleted =
            await DeleteAsync(db.Flows.Where(x => x.TimeUtc < flowLimit), cancellationToken)
            + await DeleteAsync(db.DnsQueries.Where(x => x.TimeUtc < flowLimit), cancellationToken)
            + await DeleteAsync(db.Connections.Where(x => x.LastSeenUtc < flowLimit), cancellationToken)
            + await DeleteAsync(db.TrafficSnapshots.Where(x => x.TimeUtc < snapshotLimit), cancellationToken)
            + await DeleteAsync(db.DeviceChecks.Where(x => x.TimeUtc < historyLimit), cancellationToken)
            + await DeleteAsync(db.Anomalies.Where(x => x.TimeUtc < historyLimit), cancellationToken)
            + await DeleteAsync(db.AuditLogs.Where(x => x.TimeUtc < auditLimit), cancellationToken);

        if (deleted > 0)
            logger.LogInformation("Deleted {Count} rows older than the retention settings", deleted);

        _nextCleanup = now + CleanupInterval;
    }

    /// <summary>Small steps, because one large delete would lock the table for other work.</summary>
    private static async Task<long> DeleteAsync<T>(IQueryable<T> old, CancellationToken cancellationToken) where T : class
    {
        long total = 0;
        int deleted;

        do
        {
            deleted = await old.OrderBy(row => EF.Property<object>(row, "Id")).Take(BatchSize).ExecuteDeleteAsync(cancellationToken);
            total += deleted;
        }
        while (deleted == BatchSize);

        return total;
    }
}
