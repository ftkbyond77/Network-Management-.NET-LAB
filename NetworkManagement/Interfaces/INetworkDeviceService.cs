namespace NetworkManagement.Interfaces;

public interface INetworkDeviceService
{
    Task<string> CheckDeviceAsync(
        string ipAddress,
        CancellationToken cancellationToken
    );
}