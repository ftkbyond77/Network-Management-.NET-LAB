using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using NetworkManagement.API.Security;
using NetworkManagement.Application.Auditing;
using NetworkManagement.Application.Traffic;

namespace NetworkManagement.API.Controllers;

public record HealthRow(string Name, HealthStatus Status, string? Description, double DurationMs);

public record SystemHealth(HealthStatus Status, IReadOnlyList<HealthRow> Checks);

public record SystemMetrics(double MemoryMb, double CpuSeconds, int Threads, TimeSpan Uptime, string Version, string Environment);

[Route("api/v1/system")]
public class SystemController(HealthCheckService health, IAuditTrail audit, IWebHostEnvironment environment) : PlatformController
{
    [HttpGet("health")]
    public Task<SystemHealth> Health(CancellationToken cancellationToken) => CachedAsync(async () =>
    {
        var report = await health.CheckHealthAsync(cancellationToken);
        return new SystemHealth(report.Status, report.Entries
            .Select(e => new HealthRow(e.Key, e.Value.Status, e.Value.Description, e.Value.Duration.TotalMilliseconds))
            .ToList());
    });

    [HttpGet("metrics")]
    public SystemMetrics Metrics()
    {
        using var process = Process.GetCurrentProcess();
        return new SystemMetrics(
            process.WorkingSet64 / 1024d / 1024d,
            process.TotalProcessorTime.TotalSeconds,
            process.Threads.Count,
            DateTime.UtcNow - process.StartTime.ToUniversalTime(),
            typeof(SystemController).Assembly.GetName().Version!.ToString(3),
            environment.EnvironmentName);
    }

    [HttpGet("audit")]
    [Authorize(Policy = Policies.Admin)]
    public Task<PagedResult<AuditEntry>> Audit([FromQuery] PageQuery page, CancellationToken cancellationToken) =>
        audit.GetAsync(page.ToRequest(), cancellationToken);
}
