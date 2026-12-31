using System.Net.NetworkInformation;
using Microsoft.Extensions.Options;
using NetworkManagement.Application.Collection;
using NetworkManagement.Application.Contracts;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Worker.Workers;

/// <summary>Reports status to the API and receives what the operator wants.</summary>
public class HeartbeatWorker(
    PlatformApiClient api,
    IPacketSource source,
    IProcessLookup processes,
    CollectorState state,
    IOptions<CollectorOptions> options,
    ILogger<HeartbeatWorker> logger) : BackgroundService
{
    private const int MaxSockets = 500;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.HeartbeatSeconds));
        var connected = false;

        do
        {
            try
            {
                state.Instruction = await api.SendHeartbeatAsync(CreateHeartbeat(), stoppingToken);

                if (!connected)
                    logger.LogInformation("Connected to {ApiBaseUrl}", options.Value.ApiBaseUrl);

                connected = true;
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // Capture goes on with the last instruction while the API is away.
                logger.LogWarning("Heartbeat failed: {Reason}", ex.Message);
                connected = false;
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private CollectorHeartbeat CreateHeartbeat()
    {
        IReadOnlyList<InterfaceInfo> interfaces = [];

        try
        {
            interfaces = source.GetInterfaces();
        }
        catch (Exception ex)
        {
            // Usually a missing driver: SharpPcap cannot load wpcap.dll without Npcap.
            state.LastError = $"Cannot list network interfaces. Is Npcap installed? {ex.Message}";
        }

        return new CollectorHeartbeat(
            options.Value.Name,
            Environment.MachineName,
            state.RunningInterface is not null,
            state.RunningInterface,
            state.LastError,
            state.Counters.Dropped,
            interfaces,
            ReadSockets());
    }

    private IReadOnlyList<SocketInfo> ReadSockets()
    {
        try
        {
            processes.Refresh();
            var system = IPGlobalProperties.GetIPGlobalProperties();

            var listening = system.GetActiveTcpListeners()
                .Select(l => new SocketInfo(l.Address.ToString(), l.Port, "", 0, "Listen", FindProcess(l.Port)));
            var connections = system.GetActiveTcpConnections()
                .Select(c => new SocketInfo(
                    c.LocalEndPoint.Address.ToString(), c.LocalEndPoint.Port,
                    c.RemoteEndPoint.Address.ToString(), c.RemoteEndPoint.Port,
                    c.State.ToString(), FindProcess(c.LocalEndPoint.Port)));

            return listening.Concat(connections).Take(MaxSockets).ToList();
        }
        catch (NetworkInformationException ex)
        {
            logger.LogWarning("Cannot read TCP connections: {Reason}", ex.Message);
            return [];
        }

        string? FindProcess(int port) => processes.Find(TransportProtocol.Tcp, port);
    }
}
