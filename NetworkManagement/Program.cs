using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using NetworkManagement.Interfaces;
using NetworkManagement.Models;
using NetworkManagement.Services;

// 1. Load Configuration
var configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false)
    .Build();

// 2. Configure DI
var services = new ServiceCollection();

services.AddLogging(builder =>
{
    builder.AddConsole();
    builder.SetMinimumLevel(LogLevel.Information);
});

services.Configure<NetworkMonitoringOptions>(
    configuration.GetSection("NetworkMonitoring")
);

// 3. Register Services
services.AddTransient<IPacketAnalyzer, PacketAnalyzer>();
services.AddTransient<INetworkDeviceService, NetworkDeviceService>();
services.AddTransient<NetworkMonitoringService>();

// 4. Build Container
using var provider = services.BuildServiceProvider();

// 5. Resolve Services
var logger = provider.GetRequiredService<ILogger<Program>>();

var options = provider
    .GetRequiredService<IOptions<NetworkMonitoringOptions>>()
    .Value;

var monitoringService =
    provider.GetRequiredService<NetworkMonitoringService>();

// 6. Start Monitoring
logger.LogInformation("Network Monitoring System Started");

logger.LogInformation(
    "Monitoring {DeviceCount} devices",
    options.Devices.Count
);

try
{
    await monitoringService.MonitorDevicesAsync(
        options.Devices,
        CancellationToken.None
    );

    logger.LogInformation("Monitoring completed successfully");
}
catch (Exception ex)
{
    logger.LogError(ex, "Network Monitoring failed");
}

logger.LogInformation("Network Monitoring System Stopped");