using NetworkManagement.Interfaces;

namespace NetworkManagement.Services;

public class NetworkDeviceService : INetworkDeviceService
{
    public async Task<string> CheckDeviceAsync(
        string ipAddress,
        CancellationToken cancellationToken)
    {
        Console.WriteLine($"Checking device: {ipAddress}");

        // Simulate network I/O operation
        await Task.Delay(2000, cancellationToken);

        return $"{ipAddress} - Online";
    }
}