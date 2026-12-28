using NetworkManagement.Interfaces;
using NetworkManagement.Models;

namespace NetworkManagement.Services;

public class NetworkMonitoringService
{
    private readonly IPacketAnalyzer _analyzer;
    private readonly INetworkDeviceService _deviceService;

    // Constructor Injection
    public NetworkMonitoringService(
        IPacketAnalyzer analyzer,
        INetworkDeviceService deviceService)
    {
        _analyzer = analyzer;
        _deviceService = deviceService;
    }

    public void AnalyzeTraffic(List<NetworkPacket> packets)
    {
        double totalTraffic =
            _analyzer.CalculateTotalTraffic(packets);

        double averagePacket =
            _analyzer.CalculateAveragePacketSize(packets);

        int uniqueIPs =
            _analyzer.CountUniqueIPs(packets);

        Console.WriteLine("========== TRAFFIC ANALYTICS ==========\n");

        Console.WriteLine($"Total Packets   : {packets.Count}");
        Console.WriteLine($"Unique IPs      : {uniqueIPs}");
        Console.WriteLine($"Total Traffic   : {totalTraffic} KB");
        Console.WriteLine($"Average Packet  : {averagePacket:F2} KB");
    }

    public async Task MonitorDevicesAsync(
        List<string> devices,
        CancellationToken cancellationToken)
    {
        Console.WriteLine("\n========== DEVICE MONITORING ==========\n");

        var tasks = devices
            .Select(ip => _deviceService.CheckDeviceAsync(
                ip, cancellationToken))
            .ToList();

        string[] results = await Task.WhenAll(tasks);

        foreach (var result in results)
        {
            Console.WriteLine(result);
        }
    }
}