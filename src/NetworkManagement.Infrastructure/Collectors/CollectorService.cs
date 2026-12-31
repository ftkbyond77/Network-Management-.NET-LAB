using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using NetworkManagement.Application.Collectors;
using NetworkManagement.Application.Contracts;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Domain.Exceptions;
using NetworkManagement.Infrastructure.Persistence;

namespace NetworkManagement.Infrastructure.Collectors;

public class CollectorService(PlatformDbContext db, ISocketSnapshots sockets) : ICollectorService
{
    /// <summary>A collector that misses this many seconds is shown as offline.</summary>
    public static readonly TimeSpan OnlineWindow = TimeSpan.FromSeconds(20);

    public async Task<CollectorInstruction> HandleHeartbeatAsync(
        CollectorHeartbeat heartbeat, CancellationToken cancellationToken)
    {
        var collector = await db.Collectors
            .Include(c => c.Interfaces)
            .FirstOrDefaultAsync(c => c.Name == heartbeat.Name, cancellationToken);

        if (collector is null)
        {
            collector = new Collector { Name = heartbeat.Name };
            db.Collectors.Add(collector);
        }

        collector.MachineName = heartbeat.MachineName;
        collector.LastSeenUtc = DateTime.UtcNow;
        collector.IsRunning = heartbeat.IsRunning;
        collector.RunningInterface = Shorten(heartbeat.InterfaceName, 200);
        collector.LastError = Shorten(heartbeat.LastError, 500);
        collector.PacketsDropped = heartbeat.PacketsDropped;
        UpdateInterfaces(collector, heartbeat.Interfaces);

        await db.SaveChangesAsync(cancellationToken);
        sockets.Set(heartbeat.Name, heartbeat.Sockets);

        return new CollectorInstruction(collector.ShouldRun, collector.WantedInterface, collector.Filter);
    }

    public Task<int?> FindIdAsync(string name, CancellationToken cancellationToken) =>
        db.Collectors.Where(c => c.Name == name).Select(c => (int?)c.Id).FirstOrDefaultAsync(cancellationToken);

    public async Task<List<CollectorView>> GetAllAsync(CancellationToken cancellationToken) =>
        (await db.Collectors.AsNoTracking()
            .Include(c => c.Interfaces)
            .OrderBy(c => c.Name)
            .ToListAsync(cancellationToken))
        .Select(ToView)
        .ToList();

    public async Task<CollectorView> StartAsync(
        int id, StartCollectorRequest request, CancellationToken cancellationToken)
    {
        var collector = await FindAsync(id, cancellationToken);

        if (!collector.Interfaces.Exists(i => i.Name == request.InterfaceName))
            throw new NotFoundException("The collector has no such network interface.");

        collector.ShouldRun = true;
        collector.WantedInterface = request.InterfaceName;
        collector.Filter = string.IsNullOrWhiteSpace(request.Filter) ? null : request.Filter.Trim();
        await db.SaveChangesAsync(cancellationToken);

        return ToView(collector);
    }

    public async Task<CollectorView> StopAsync(int id, CancellationToken cancellationToken)
    {
        var collector = await FindAsync(id, cancellationToken);
        collector.ShouldRun = false;
        await db.SaveChangesAsync(cancellationToken);

        return ToView(collector);
    }

    private async Task<Collector> FindAsync(int id, CancellationToken cancellationToken) =>
        await db.Collectors.Include(c => c.Interfaces).FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
        ?? throw new NotFoundException("Collector not found.");

    /// <summary>Changes only what differs, so a normal heartbeat updates a single row.</summary>
    private static void UpdateInterfaces(Collector collector, IReadOnlyList<InterfaceInfo> current)
    {
        // An empty list means the collector could not read them. Keep what is known.
        if (current.Count == 0)
            return;

        collector.Interfaces.RemoveAll(old => current.All(i => i.Name != old.Name));

        foreach (var info in current.DistinctBy(i => i.Name))
        {
            var stored = collector.Interfaces.Find(i => i.Name == info.Name);
            if (stored is null)
                collector.Interfaces.Add(stored = new CollectorInterface { Name = info.Name });

            stored.Description = Shorten(info.Description, 300) ?? info.Name;
            stored.Addresses = Shorten(string.Join(',', info.Addresses), 1000) ?? string.Empty;
            stored.IsUp = info.IsUp;
        }
    }

    private static CollectorView ToView(Collector c)
    {
        var isOnline = c.LastSeenUtc > DateTime.UtcNow - OnlineWindow;

        return new CollectorView(
            c.Id, c.Name, c.MachineName, isOnline, isOnline && c.IsRunning, c.ShouldRun,
            c.RunningInterface, c.WantedInterface, c.Filter, c.LastError, c.PacketsDropped, c.LastSeenUtc,
            c.Interfaces
                .OrderByDescending(i => i.IsUp && i.Addresses.Length > 0).ThenBy(i => i.Description)
                .Select(i => new InterfaceInfo(
                    i.Name, i.Description, i.Addresses.Split(',', StringSplitOptions.RemoveEmptyEntries), i.IsUp))
                .ToList());
    }

    private static string? Shorten(string? text, int length) =>
        text is null || text.Length <= length ? text : text[..length];
}

public class SocketSnapshots : ISocketSnapshots
{
    private readonly ConcurrentDictionary<string, IReadOnlyList<SocketInfo>> _sockets = new();

    public void Set(string collectorName, IReadOnlyList<SocketInfo> sockets) => _sockets[collectorName] = sockets;

    public IReadOnlyDictionary<string, IReadOnlyList<SocketInfo>> GetAll() => _sockets;
}
