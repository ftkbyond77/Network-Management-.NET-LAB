using Microsoft.Extensions.Options;
using NetworkManagement.Application.Configuration;
using NetworkManagement.Application.Realtime;
using NetworkManagement.Application.Services;

namespace NetworkManagement.API.BackgroundServices;

public class DeviceMonitor(
    IServiceScopeFactory scopes, IRealtimeNotifier notifier,
    IOptions<NetworkMonitoringOptions> options, ILogger<DeviceMonitor> logger)
    : PeriodicService(scopes, logger, TimeSpan.FromSeconds(options.Value.IntervalSeconds))
{
    protected override async Task RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var results = await services.GetRequiredService<NetworkMonitoringService>()
            .MonitorDevicesAsync(cancellationToken);

        if (results.Count > 0)
            await notifier.SendAsync(RealtimeMessages.Devices, results.Count, cancellationToken);
    }
}
