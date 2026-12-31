using NetworkManagement.Application.Interfaces;
using NetworkManagement.Application.Models;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Demo;

/// <summary>
/// Demo only: waits, then always answers Online without touching the network.
/// The delay shows that devices are checked side by side, not one after another.
/// </summary>
public class SimulatedDeviceService : INetworkDeviceService
{
    public async Task<DeviceCheckResult> CheckDeviceAsync(
        string ipAddress,
        CancellationToken cancellationToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);

        return new DeviceCheckResult(ipAddress, DeviceStatus.Online);
    }
}
