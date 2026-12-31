using NetworkManagement.Application.Models;
using NetworkManagement.Domain.Entities;

namespace NetworkManagement.Application.Interfaces;

public interface IDeviceRepository
{
    Task<List<NetworkDevice>> GetAllAsync(
        CancellationToken cancellationToken
    );

    Task<NetworkDevice?> GetByIpAddressAsync(
        string ipAddress,
        CancellationToken cancellationToken
    );

    Task AddAsync(
        NetworkDevice device,
        CancellationToken cancellationToken
    );

    /// <returns>False when there is no such device.</returns>
    Task<bool> DeleteAsync(
        int id,
        CancellationToken cancellationToken
    );

    /// <summary>Stores the latest status of each device and adds it to the history.</summary>
    Task SaveCheckResultsAsync(
        IReadOnlyCollection<DeviceCheckResult> results,
        DateTime checkedAtUtc,
        CancellationToken cancellationToken
    );

    /// <summary>Checks of one device since a point in time, oldest first.</summary>
    Task<List<DeviceCheck>> GetHistoryAsync(
        int deviceId,
        DateTime sinceUtc,
        CancellationToken cancellationToken
    );
}
