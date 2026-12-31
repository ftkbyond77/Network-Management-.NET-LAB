using NetworkManagement.Application.Models;

namespace NetworkManagement.Application.Interfaces;

public interface INetworkDeviceService
{
    Task<DeviceCheckResult> CheckDeviceAsync(
        string ipAddress,
        CancellationToken cancellationToken
    );
}
