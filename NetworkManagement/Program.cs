
 // #:include Models/*.cs

using NetworkManagement.Interfaces;
using NetworkManagement.Models;
using NetworkManagement.Services;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics;

Console.WriteLine("========== NETWORK ANALYTICS v3 ==========\n");

// 1. Register Dependencies
var services = new ServiceCollection();

services.AddTransient<IPacketAnalyzer, PacketAnalyzer>();
services.AddTransient<INetworkDeviceService, NetworkDeviceService>();

// Register Main Service
services.AddTransient<NetworkMonitoringService>();

// 2. Build DI Container
using var serviceProvider = services.BuildServiceProvider();

// 3. Resolve Main Service
var monitoringService =
    serviceProvider.GetRequiredService<NetworkMonitoringService>();

// 4. Create Packets
var packets = new List<NetworkPacket>
{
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
};

// 5. Analyze Traffic
monitoringService.AnalyzeTraffic(packets);

// 6. Prepare Devices
var devices = new List<string>
{
    "192.168.1.1",
    "192.168.1.2",
    "192.168.1.3",
    "192.168.1.4",
    "192.168.1.5"
};

// 7. Monitor Devices
var stopwatch = Stopwatch.StartNew();

await monitoringService.MonitorDevicesAsync(
    devices,
    CancellationToken.None);

stopwatch.Stop();

// 8. Display Summary
Console.WriteLine("\n========== MONITORING SUMMARY ==========");
Console.WriteLine($"Devices Checked : {devices.Count}");
Console.WriteLine($"Total Time      : {stopwatch.Elapsed.TotalSeconds:F2} seconds");


// Dependency Injection Lifetime Comparison Type
// TRANSIENT vs SCOPED vs SINGLETON
var transientServices = new ServiceCollection();
transientServices.AddTransient<LifetimeDemoService>();

var scopedServices = new ServiceCollection();
scopedServices.AddScoped<LifetimeDemoService>();

var singletonServices = new ServiceCollection();
singletonServices.AddSingleton<LifetimeDemoService>();

// Transient
using (var provider = transientServices.BuildServiceProvider())
{
    var a = provider.GetRequiredService<LifetimeDemoService>();
    var b = provider.GetRequiredService<LifetimeDemoService>();

    Console.WriteLine("TRANSIENT");
    Console.WriteLine(a.Id);
    Console.WriteLine(b.Id);
}

// Scoped
using (var provider = scopedServices.BuildServiceProvider())
{
    using var scope1 = provider.CreateScope();
    using var scope2 = provider.CreateScope();

    var a = scope1.ServiceProvider.GetRequiredService<LifetimeDemoService>();
    var b = scope1.ServiceProvider.GetRequiredService<LifetimeDemoService>();
    var c = scope2.ServiceProvider.GetRequiredService<LifetimeDemoService>();

    Console.WriteLine("\nSCOPED");
    Console.WriteLine(a.Id);
    Console.WriteLine(b.Id);
    Console.WriteLine(c.Id);
}


// Singleton
using (var provider = singletonServices.BuildServiceProvider())
{
    var a = provider.GetRequiredService<LifetimeDemoService>();
    var b = provider.GetRequiredService<LifetimeDemoService>();

    Console.WriteLine("\nSINGLETON");
    Console.WriteLine(a.Id);
    Console.WriteLine(b.Id);
}