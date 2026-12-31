namespace NetworkManagement.Application.Contracts;

public record InterfaceInfo(
    string Name,
    string Description,
    IReadOnlyList<string> Addresses,
    bool IsUp
);

/// <summary>
/// A TCP connection or listening port as the operating system reports it, not as seen in packets.
/// </summary>
public record SocketInfo(
    string LocalAddress,
    int LocalPort,
    string RemoteAddress,
    int RemotePort,
    string State,
    string? Process = null
);

/// <summary>Sent by a collector every few seconds.</summary>
public record CollectorHeartbeat(
    string Name,
    string MachineName,
    bool IsRunning,
    string? InterfaceName,
    string? LastError,
    long PacketsDropped,
    IReadOnlyList<InterfaceInfo> Interfaces,
    IReadOnlyList<SocketInfo> Sockets
);

/// <summary>The answer to a heartbeat: what the operator wants the collector to do.</summary>
public record CollectorInstruction(
    bool ShouldRun,
    string? InterfaceName,
    string? Filter
);
