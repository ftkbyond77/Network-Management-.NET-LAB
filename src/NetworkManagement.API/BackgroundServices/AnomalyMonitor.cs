using Microsoft.Extensions.Options;
using NetworkManagement.Application.Anomalies;
using NetworkManagement.Application.Observability;
using NetworkManagement.Application.Realtime;

namespace NetworkManagement.API.BackgroundServices;

public class AnomalyMonitor(
    IServiceScopeFactory scopes, IRealtimeNotifier notifier, PlatformMetrics metrics,
    IOptions<AnomalyDetectionOptions> options, ILogger<AnomalyMonitor> logger)
    : PeriodicService(scopes, logger, TimeSpan.FromSeconds(options.Value.IntervalSeconds))
{
    protected override async Task RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled)
            return;

        foreach (var anomaly in await services.GetRequiredService<IAnomalyService>().AnalyzeAsync(cancellationToken))
        {
            logger.LogWarning("Anomaly {Type} ({Severity}): {Explanation}", anomaly.Type, anomaly.Severity, anomaly.Explanation);
            metrics.AnomalyFound(anomaly);
            await notifier.SendAsync(RealtimeMessages.Anomaly, anomaly, cancellationToken);
        }
    }
}
