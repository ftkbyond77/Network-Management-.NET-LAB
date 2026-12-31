using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using NetworkManagement.Application.Configuration;
using NetworkManagement.Application.Interfaces;
using NetworkManagement.Application.Services;
using NetworkManagement.Commands;
using NetworkManagement.Demo;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Infrastructure.Monitoring;
using NetworkManagement.Infrastructure.Persistence.Repositories;

const string Usage = """
    Usage: NetworkManagement [command]

      monitor   Check every configured device once (default)
      watch     Check repeatedly until Ctrl+C
      demo      Run the v3 lesson with sample data
    """;

var command = args.Length > 0 && !args[0].StartsWith('-') ? args[0] : "monitor";

if (command is not ("monitor" or "watch" or "demo"))
{
    Console.Error.WriteLine($"Unknown command: {command}\n\n{Usage}");
    return 2;
}

// 1. The host loads appsettings.json, environment variables and arguments, and
//    sets up logging and DI. The content root is the output folder, so the app
//    finds its settings whatever folder it is started from.
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

// 2. Configuration, checked before any work starts
builder.Services.AddSingleton<
    IValidateOptions<NetworkMonitoringOptions>,
    NetworkMonitoringOptionsValidator>();

builder.Services
    .AddOptions<NetworkMonitoringOptions>()
    .BindConfiguration(NetworkMonitoringOptions.SectionName)
    .ValidateOnStart();

// 3. Services
builder.Services.AddTransient<IPacketAnalyzer, PacketAnalyzer>();
builder.Services.AddTransient<INetworkDeviceService, PingDeviceService>();
builder.Services.AddTransient<NetworkMonitoringService>();
builder.Services.AddTransient<MonitorCommand>();
builder.Services.AddTransient<DemoCommand>();

builder.Services.AddSingleton<IDeviceRepository>(provider =>
    new InMemoryDeviceRepository(
        provider.GetRequiredService<IOptions<NetworkMonitoringOptions>>()
            .Value.Devices
            .Select(device => new NetworkDevice
            {
                IpAddress = device.IpAddress,
                Name = device.Name,
                DeviceType = device.DeviceType
            })));

using var host = builder.Build();

var logger = host.Services.GetRequiredService<ILogger<Program>>();

// 4. Ctrl+C cancels this token, which every async call below receives
var stopping = host.Services
    .GetRequiredService<IHostApplicationLifetime>()
    .ApplicationStopping;

try
{
    await host.StartAsync();

    var run = command switch
    {
        "watch" => host.Services.GetRequiredService<MonitorCommand>().WatchAsync(stopping),
        "demo" => host.Services.GetRequiredService<DemoCommand>().RunAsync(stopping),
        _ => host.Services.GetRequiredService<MonitorCommand>().RunOnceAsync(stopping)
    };

    await run;

    await host.StopAsync();
    return 0;
}
catch (OptionsValidationException ex)
{
    Console.Error.WriteLine("Invalid configuration:");

    foreach (var failure in ex.Failures)
        Console.Error.WriteLine($"  - {failure}");

    return 1;
}
catch (OperationCanceledException) when (stopping.IsCancellationRequested)
{
    logger.LogInformation("Stopped by user");
    await host.StopAsync();

    // Ctrl+C is the normal way to end watch, but it interrupts a single check.
    return command == "watch" ? 0 : 130;
}
catch (Exception ex)
{
    logger.LogError(ex, "Network monitoring failed");
    return 1;
}
