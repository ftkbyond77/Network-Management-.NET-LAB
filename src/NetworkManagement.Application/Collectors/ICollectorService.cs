using NetworkManagement.Application.Contracts;

namespace NetworkManagement.Application.Collectors;

public record CollectorView(
    int Id, string Name, string MachineName, bool IsOnline, bool IsRunning, bool ShouldRun,
    string? RunningInterface, string? WantedInterface, string? Filter, string? LastError,
    long PacketsDropped, DateTime LastSeenUtc, IReadOnlyList<InterfaceInfo> Interfaces);

public record StartCollectorRequest(string InterfaceName, string? Filter);

public interface ICollectorService
{
    Task<CollectorInstruction> HandleHeartbeatAsync(CollectorHeartbeat heartbeat, CancellationToken cancellationToken);
    Task<int?> FindIdAsync(string name, CancellationToken cancellationToken);
    Task<List<CollectorView>> GetAllAsync(CancellationToken cancellationToken);
    Task<CollectorView> StartAsync(int id, StartCollectorRequest request, CancellationToken cancellationToken);
    Task<CollectorView> StopAsync(int id, CancellationToken cancellationToken);
}

/// <summary>The latest operating-system connections of each collector. Not stored.</summary>
public interface ISocketSnapshots
{
    void Set(string collectorName, IReadOnlyList<SocketInfo> sockets);
    IReadOnlyDictionary<string, IReadOnlyList<SocketInfo>> GetAll();
}
