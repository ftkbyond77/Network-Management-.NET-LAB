using System.Net;
using System.Net.NetworkInformation;
using Microsoft.Extensions.Options;
using NetworkManagement.Application.Configuration;
using NetworkManagement.Application.Interfaces;
using NetworkManagement.Application.Models;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Infrastructure.Monitoring;

/// <summary>
/// Sends one ICMP echo request. Offline means "no answer": some devices and
/// firewalls ignore ping even though they are running.
/// </summary>
public class PingDeviceService : INetworkDeviceService
{
    private readonly TimeSpan _timeout;

    public PingDeviceService(IOptions<NetworkMonitoringOptions> options)
    {
        _timeout = TimeSpan.FromSeconds(options.Value.TimeoutSeconds);
    }

    public async Task<DeviceCheckResult> CheckDeviceAsync(
        string ipAddress,
        CancellationToken cancellationToken)
    {
        // Ping supports one request at a time, so each check gets its own.
        using var ping = new Ping();

        // On Windows a cancelled ping still runs until its timeout. WaitAsync
        // stops waiting at once; Ping cleans itself up when the request ends.
        var reply = await ping
            .SendPingAsync(
                IPAddress.Parse(ipAddress),
                _timeout,
                cancellationToken: cancellationToken)
            .WaitAsync(cancellationToken);

        return reply.Status == IPStatus.Success
            ? new DeviceCheckResult(
                ipAddress,
                DeviceStatus.Online,
                TimeSpan.FromMilliseconds(reply.RoundtripTime))
            : new DeviceCheckResult(ipAddress, DeviceStatus.Offline);
    }
}
