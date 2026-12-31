using Microsoft.Extensions.Options;
using NetworkManagement.Application.Configuration;
using NetworkManagement.Application.Models;
using NetworkManagement.Application.Services;

namespace NetworkManagement.Commands;

public class MonitorCommand(
    NetworkMonitoringService monitoringService,
    IOptions<NetworkMonitoringOptions> options)
{
    public async Task RunOnceAsync(CancellationToken cancellationToken) =>
        Print(await monitoringService.MonitorDevicesAsync(cancellationToken));

    /// <summary>Repeats until the token is cancelled, normally by Ctrl+C.</summary>
    public async Task WatchAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(
            TimeSpan.FromSeconds(options.Value.IntervalSeconds)
        );

        do
        {
            await RunOnceAsync(cancellationToken);
        }
        while (await timer.WaitForNextTickAsync(cancellationToken));
    }

    public static void Print(IEnumerable<DeviceCheckResult> results)
    {
        Console.WriteLine("\n========== DEVICE MONITORING ==========");

        foreach (var result in results)
        {
            var time = result.RoundTripTime is { } rtt
                ? $" ({rtt.TotalMilliseconds:F0} ms)"
                : string.Empty;

            Console.WriteLine($"{result.IpAddress} - {result.Status}{time}");
        }
    }
}
