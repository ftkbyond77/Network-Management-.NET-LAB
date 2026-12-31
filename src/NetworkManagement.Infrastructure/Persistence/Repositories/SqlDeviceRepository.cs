using Microsoft.EntityFrameworkCore;
using NetworkManagement.Application.Interfaces;
using NetworkManagement.Application.Models;
using NetworkManagement.Domain.Entities;

namespace NetworkManagement.Infrastructure.Persistence.Repositories;

public class SqlDeviceRepository(PlatformDbContext db) : IDeviceRepository
{
    public Task<List<NetworkDevice>> GetAllAsync(CancellationToken cancellationToken) =>
        db.Devices.AsNoTracking().OrderBy(d => d.Id).ToListAsync(cancellationToken);

    public Task<NetworkDevice?> GetByIpAddressAsync(
        string ipAddress, CancellationToken cancellationToken) =>
        db.Devices.AsNoTracking().FirstOrDefaultAsync(d => d.IpAddress == ipAddress, cancellationToken);

    public async Task AddAsync(NetworkDevice device, CancellationToken cancellationToken)
    {
        db.Devices.Add(device);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken) =>
        await db.Devices.Where(d => d.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;

    public async Task SaveCheckResultsAsync(
        IReadOnlyCollection<DeviceCheckResult> results,
        DateTime checkedAtUtc,
        CancellationToken cancellationToken)
    {
        var addresses = results.Select(r => r.IpAddress).ToList();

        // One query for all devices, not one per result.
        var devices = await db.Devices
            .Where(d => addresses.Contains(d.IpAddress))
            .ToDictionaryAsync(d => d.IpAddress, cancellationToken);

        foreach (var result in results)
        {
            // A device may have been deleted while it was being checked.
            if (devices.TryGetValue(result.IpAddress, out var device))
                db.DeviceChecks.Add(device.Apply(result, checkedAtUtc));
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<List<DeviceCheck>> GetHistoryAsync(
        int deviceId, DateTime sinceUtc, CancellationToken cancellationToken) =>
        db.DeviceChecks.AsNoTracking()
            .Where(c => c.DeviceId == deviceId && c.TimeUtc >= sinceUtc)
            .OrderBy(c => c.TimeUtc)
            .ToListAsync(cancellationToken);
}
