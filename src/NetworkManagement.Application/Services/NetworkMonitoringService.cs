using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NetworkManagement.Application.Configuration;
using NetworkManagement.Application.Interfaces;
using NetworkManagement.Application.Models;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Application.Services;

public class NetworkMonitoringService
{
    private readonly IPacketAnalyzer _analyzer;
    private readonly INetworkDeviceService _deviceService;
    private readonly IDeviceRepository _deviceRepository;
    private readonly NetworkMonitoringOptions _options;
    private readonly ILogger<NetworkMonitoringService> _logger;

    public NetworkMonitoringService(
        IPacketAnalyzer analyzer,
        INetworkDeviceService deviceService,
        IDeviceRepository deviceRepository,
        IOptions<NetworkMonitoringOptions> options,
        ILogger<NetworkMonitoringService> logger)
    {
        _analyzer = analyzer;
        _deviceService = deviceService;
        _deviceRepository = deviceRepository;
        _options = options.Value;
        _logger = logger;
    }

    public TrafficSummary AnalyzeTraffic(List<NetworkPacket> packets)
    {
        var summary = new TrafficSummary(
            packets.Count,
            _analyzer.CountUniqueIPs(packets),
            _analyzer.CalculateTotalTraffic(packets),
            _analyzer.CalculateAveragePacketSize(packets)
        );

        _logger.LogInformation(
            "Packets: {PacketCount}, Unique IPs: {UniqueIPs}, Traffic: {Traffic} KB",
            summary.TotalPackets,
            summary.UniqueIPs,
            summary.TotalTrafficKB
        );

        return summary;
    }

    /// <summary>Checks every device once. Results keep the repository's order.</summary>
    public async Task<IReadOnlyList<DeviceCheckResult>> MonitorDevicesAsync(
        CancellationToken cancellationToken)
    {
        var devices = await _deviceRepository.GetAllAsync(cancellationToken);

        _logger.LogInformation("Checking {DeviceCount} devices", devices.Count);

        // Every task starts now, but only MaxConcurrentDevices can hold the
        // semaphore; the rest wait without blocking a thread.
        using var gate = new SemaphoreSlim(_options.MaxConcurrentDevices);

        var results = await Task.WhenAll(
            devices.Select(device => CheckAsync(device, gate, cancellationToken))
        );

        await _deviceRepository.SaveCheckResultsAsync(
            results,
            DateTime.UtcNow,
            cancellationToken
        );

        return results;
    }

    private async Task<DeviceCheckResult> CheckAsync(
        NetworkDevice device,
        SemaphoreSlim gate,
        CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);

        try
        {
            var result = await _deviceService.CheckDeviceAsync(
                device.IpAddress,
                cancellationToken
            );

            _logger.LogInformation(
                "Device {DeviceName} ({IPAddress}) is {Status}",
                device.Name,
                device.IpAddress,
                result.Status
            );

            return result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // One broken check must not stop the others.
            _logger.LogError(ex, "Failed to check {IPAddress}", device.IpAddress);

            return new DeviceCheckResult(device.IpAddress, DeviceStatus.Error);
        }
        finally
        {
            gate.Release();
        }
    }
}
