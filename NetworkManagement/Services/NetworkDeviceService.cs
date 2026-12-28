using Microsoft.Extensions.Logging;
using NetworkManagement.Interfaces;

namespace NetworkManagement.Services;

public class NetworkDeviceService : INetworkDeviceService
{
    private readonly ILogger<NetworkDeviceService> _logger;

    public NetworkDeviceService(
        ILogger<NetworkDeviceService> logger)
    {
        _logger = logger;
    }

    public async Task<string> CheckDeviceAsync(
        string ipAddress,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "Starting device check: {IPAddress}",
            ipAddress
        );

        try
        {
            await Task.Delay(2000, cancellationToken);

            _logger.LogInformation(
                "Device check completed: {IPAddress}",
                ipAddress
            );

            return $"{ipAddress} - Online";
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning(
                "Device check cancelled: {IPAddress}",
                ipAddress
            );

            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to check device: {IPAddress}",
                ipAddress
            );

            throw;
        }
    }
}