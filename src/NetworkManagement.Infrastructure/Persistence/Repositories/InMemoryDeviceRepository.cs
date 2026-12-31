using NetworkManagement.Application.Interfaces;
using NetworkManagement.Application.Models;
using NetworkManagement.Domain.Entities;

namespace NetworkManagement.Infrastructure.Persistence.Repositories;

/// <summary>Keeps devices only while the program runs. Used by the console app and tests.</summary>
public class InMemoryDeviceRepository : IDeviceRepository
{
    private readonly Lock _lock = new();
    private readonly List<NetworkDevice> _devices;
    private readonly List<DeviceCheck> _checks = [];

    public InMemoryDeviceRepository(IEnumerable<NetworkDevice> devices)
    {
        _devices = devices.ToList();

        for (var i = 0; i < _devices.Count; i++)
            _devices[i].Id = i + 1;
    }

    public Task<List<NetworkDevice>> GetAllAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_lock)
            return Task.FromResult(_devices.ToList());
    }

    public Task<NetworkDevice?> GetByIpAddressAsync(
        string ipAddress,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_lock)
            return Task.FromResult(_devices.FirstOrDefault(d => d.IpAddress == ipAddress));
    }

    public Task AddAsync(NetworkDevice device, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_lock)
        {
            device.Id = _devices.Count == 0 ? 1 : _devices.Max(d => d.Id) + 1;
            _devices.Add(device);
        }

        return Task.CompletedTask;
    }

    public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_lock)
            return Task.FromResult(_devices.RemoveAll(d => d.Id == id) > 0);
    }

    public Task SaveCheckResultsAsync(
        IReadOnlyCollection<DeviceCheckResult> results,
        DateTime checkedAtUtc,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_lock)
        {
            foreach (var result in results)
            {
                if (_devices.Find(d => d.IpAddress == result.IpAddress) is { } device)
                    _checks.Add(device.Apply(result, checkedAtUtc));
            }
        }

        return Task.CompletedTask;
    }

    public Task<List<DeviceCheck>> GetHistoryAsync(
        int deviceId,
        DateTime sinceUtc,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_lock)
            return Task.FromResult(
                _checks.Where(c => c.DeviceId == deviceId && c.TimeUtc >= sinceUtc).ToList());
    }
}
