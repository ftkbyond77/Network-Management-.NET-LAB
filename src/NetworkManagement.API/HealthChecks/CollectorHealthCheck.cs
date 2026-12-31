using Microsoft.Extensions.Diagnostics.HealthChecks;
using NetworkManagement.Application.Collectors;

namespace NetworkManagement.API.HealthChecks;

/// <summary>Degraded, not unhealthy: the platform still works without new traffic.</summary>
public class CollectorHealthCheck(ICollectorService collectors) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var all = await collectors.GetAllAsync(cancellationToken);
        var problems = all
            .Where(c => c.ShouldRun && !c.IsRunning)
            .Select(c => c.IsOnline ? $"{c.Name}: {c.LastError ?? "starting"}" : $"{c.Name} is offline")
            .ToList();

        return all.Count == 0 ? HealthCheckResult.Degraded("No collector has connected yet.")
            : problems.Count > 0 ? HealthCheckResult.Degraded(string.Join("; ", problems))
            : HealthCheckResult.Healthy($"{all.Count(c => c.IsRunning)} of {all.Count} collectors are capturing.");
    }
}
