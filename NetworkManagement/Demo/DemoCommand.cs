using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NetworkManagement.Application.Configuration;
using NetworkManagement.Application.Interfaces;
using NetworkManagement.Application.Services;
using NetworkManagement.Commands;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Infrastructure.Persistence.Repositories;

namespace NetworkManagement.Demo;

/// <summary>The NETWORK ANALYTICS v3 lesson. Everything here is sample data.</summary>
public class DemoCommand(
    IPacketAnalyzer analyzer,
    IOptions<NetworkMonitoringOptions> options,
    ILogger<NetworkMonitoringService> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        Console.WriteLine("========== NETWORK ANALYTICS v3 ==========");
        Console.WriteLine("DEMO: sample packets and simulated devices, not real traffic\n");

        // Built by hand so the simulated parts never enter the real DI container.
        var service = new NetworkMonitoringService(
            analyzer,
            new SimulatedDeviceService(),
            new InMemoryDeviceRepository(SampleDevices()),
            options,
            logger
        );

        var summary = service.AnalyzeTraffic(SamplePackets());

        Console.WriteLine("========== TRAFFIC ANALYTICS ==========");
        Console.WriteLine($"Total Packets  : {summary.TotalPackets}");
        Console.WriteLine($"Unique IPs     : {summary.UniqueIPs}");
        Console.WriteLine($"Total Traffic  : {summary.TotalTrafficKB} KB");
        Console.WriteLine($"Average Packet : {summary.AveragePacketKB:F2} KB");

        var stopwatch = Stopwatch.StartNew();
        var results = await service.MonitorDevicesAsync(cancellationToken);
        stopwatch.Stop();

        MonitorCommand.Print(results);

        Console.WriteLine("\n========== MONITORING SUMMARY ==========");
        Console.WriteLine($"Devices Checked : {results.Count}");
        Console.WriteLine($"Total Time      : {stopwatch.Elapsed.TotalSeconds:F2} seconds");

        ShowLifetimes();
    }

    private static List<NetworkPacket> SamplePackets() =>
    [
        new TcpPacket("192.168.1.10", 120, 50000, 443, "SYN"),
        new UdpPacket("192.168.1.15", 12, 53000, 53),
        new TcpPacket("192.168.1.20", 250, 50001, 80, "ACK"),
        new UdpPacket("192.168.1.30", 80, 53001, 443),
        new TcpPacket("192.168.1.10", 300, 50002, 443, "PSH"),
        new TcpPacket("192.168.1.20", 170, 50003, 443, "ACK"),
        new IcmpPacket("192.168.1.40", 20, "Echo Request", 0),
        new UdpPacket("192.168.1.15", 45, 53002, 53),
        new TcpPacket("192.168.1.30", 210, 50004, 80, "ACK"),
        new UdpPacket("192.168.1.10", 90, 53003, 53)
    ];

    private static IEnumerable<NetworkDevice> SampleDevices() =>
        Enumerable.Range(1, 5).Select(i => new NetworkDevice
        {
            IpAddress = $"192.168.1.{i}",
            Name = $"Sample device {i}"
        });

    /// <summary>Same Id means the container returned the same object.</summary>
    private static void ShowLifetimes()
    {
        ShowLifetime("TRANSIENT: a new object every time", ServiceLifetime.Transient);
        ShowLifetime("SCOPED: one object per scope", ServiceLifetime.Scoped);
        ShowLifetime("SINGLETON: one object for the whole app", ServiceLifetime.Singleton);
    }

    private static void ShowLifetime(string title, ServiceLifetime lifetime)
    {
        IServiceCollection services = new ServiceCollection();
        services.Add(new ServiceDescriptor(
            typeof(LifetimeDemoService), typeof(LifetimeDemoService), lifetime));

        using var provider = services.BuildServiceProvider();
        using var scope1 = provider.CreateScope();
        using var scope2 = provider.CreateScope();

        Console.WriteLine($"\n{title}");
        Console.WriteLine($"  scope 1: {GetId(scope1)}");
        Console.WriteLine($"  scope 1: {GetId(scope1)}");
        Console.WriteLine($"  scope 2: {GetId(scope2)}");
    }

    private static Guid GetId(IServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<LifetimeDemoService>().Id;
}
