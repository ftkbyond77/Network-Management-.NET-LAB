using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NetworkManagement.Application.Anomalies;
using NetworkManagement.Application.Traffic;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Domain.Enums;
using NetworkManagement.Domain.Exceptions;
using NetworkManagement.Infrastructure.Persistence;

namespace NetworkManagement.Infrastructure.Anomalies;

public class AnomalyService(
    PlatformDbContext db, IEnumerable<IAnomalyDetector> detectors, IOptions<AnomalyDetectionOptions> options) : IAnomalyService
{
    private const int MaxFlows = 20_000;

    public async Task<List<AnomalyEvent>> AnalyzeAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var now = DateTime.UtcNow;
        var currentStart = now.AddMinutes(-1);
        var baselineStart = currentStart.AddMinutes(-settings.BaselineMinutes);
        var quietSince = now.AddMinutes(-settings.CooldownMinutes);

        // Collectors and adapters differ, so each one has its own "normal".
        var adapters = (await db.TrafficSnapshots.AsNoTracking()
                .Where(s => s.TimeUtc >= baselineStart).ToListAsync(cancellationToken))
            .ToLookup(s => new { s.CollectorId, s.InterfaceName });
        var recent = await db.Anomalies.AsNoTracking()
            .Where(a => a.TimeUtc >= quietSince)
            .Select(a => new { a.CollectorId, a.Type, a.SourceIp, a.TargetIp })
            .ToListAsync(cancellationToken);

        var added = new List<AnomalyEvent>();

        foreach (var adapter in adapters)
        {
            var current = adapter.Where(s => s.TimeUtc >= currentStart).ToList();
            if (current.Count == 0)
                continue;

            var flows = await db.Flows.AsNoTracking()
                .Where(f => f.TimeUtc >= currentStart && f.Protocol == TransportProtocol.Tcp
                            && f.CollectorId == adapter.Key.CollectorId && f.InterfaceName == adapter.Key.InterfaceName)
                .OrderByDescending(f => f.SynCount)
                .Take(MaxFlows)
                .Select(f => new TcpFlow(f.SourceIp, f.DestinationIp, f.SourcePort, f.DestinationPort, f.SynCount))
                .ToListAsync(cancellationToken);

            var window = new AnalysisWindow(
                current, adapter.Where(s => s.TimeUtc < currentStart).ToList(), flows, settings);

            added.AddRange(
                from finding in detectors.SelectMany(d => d.Detect(window))
                where !recent.Exists(r => r.CollectorId == adapter.Key.CollectorId && r.Type == finding.Type
                                          && r.SourceIp == finding.SourceIp && r.TargetIp == finding.TargetIp)
                select new AnomalyEvent
                {
                    CollectorId = adapter.Key.CollectorId,
                    TimeUtc = now,
                    Type = finding.Type,
                    Severity = finding.Severity,
                    SourceIp = finding.SourceIp,
                    TargetIp = finding.TargetIp,
                    Explanation = finding.Explanation,
                    Metric = finding.Metric,
                    Value = finding.Value,
                    Threshold = finding.Threshold,
                    Confidence = finding.Confidence
                });
        }

        db.Anomalies.AddRange(added);
        await db.SaveChangesAsync(cancellationToken);
        return added;
    }

    public async Task<PagedResult<AnomalyEvent>> GetAsync(
        AnomalyFilter filter, PageRequest page, CancellationToken cancellationToken)
    {
        var query = db.Anomalies.AsNoTracking().Where(a => a.TimeUtc >= filter.SinceUtc);

        if (filter.Severity is { } severity) query = query.Where(a => a.Severity == severity);
        if (filter.Type is { } type) query = query.Where(a => a.Type == type);
        if (filter.CollectorId is { } collectorId) query = query.Where(a => a.CollectorId == collectorId);
        if (filter.OnlyOpen) query = query.Where(a => a.AcknowledgedUtc == null);

        return new PagedResult<AnomalyEvent>(
            await query.OrderByDescending(a => a.Id)
                .Skip((page.Page - 1) * page.PageSize).Take(page.PageSize)
                .ToListAsync(cancellationToken),
            page.Page, page.PageSize, await query.LongCountAsync(cancellationToken));
    }

    public async Task<AnomalyEvent> GetByIdAsync(long id, CancellationToken cancellationToken) =>
        await db.Anomalies.FindAsync([id], cancellationToken) ?? throw new NotFoundException("Anomaly not found.");

    public async Task<AnomalyEvent> AcknowledgeAsync(long id, string userName, CancellationToken cancellationToken)
    {
        var anomaly = await GetByIdAsync(id, cancellationToken);

        if (anomaly.AcknowledgedUtc is null)
        {
            anomaly.AcknowledgedBy = userName;
            anomaly.AcknowledgedUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }

        return anomaly;
    }

    public Task<int> CountOpenAsync(CancellationToken cancellationToken) =>
        db.Anomalies.CountAsync(a => a.AcknowledgedUtc == null, cancellationToken);
}
