using NetworkManagement.Application.Models;
using NetworkManagement.Domain.Entities;

namespace NetworkManagement.Infrastructure.Persistence.Repositories;

internal static class DeviceCheckExtensions
{
    /// <summary>Copies a result onto the device and returns the matching history entry.</summary>
    public static DeviceCheck Apply(
        this NetworkDevice device, DeviceCheckResult result, DateTime checkedAtUtc)
    {
        device.Status = result.Status;
        device.LastCheckedUtc = checkedAtUtc;
        device.LastRoundTripMs = result.RoundTripTime?.TotalMilliseconds;

        return new DeviceCheck
        {
            DeviceId = device.Id,
            TimeUtc = checkedAtUtc,
            Status = result.Status,
            RoundTripMs = device.LastRoundTripMs
        };
    }
}
