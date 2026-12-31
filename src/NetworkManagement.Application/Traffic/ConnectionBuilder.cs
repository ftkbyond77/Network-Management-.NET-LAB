using NetworkManagement.Application.Contracts;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Application.Traffic;

/// <summary>Joins the two directions of each conversation and works out who started it.</summary>
public static class ConnectionBuilder
{
    public static List<ConnectionRecord> Build(int collectorId, IEnumerable<FlowRecord> flows) =>
        flows
            .Where(f => f.Protocol is TransportProtocol.Tcp or TransportProtocol.Udp)
            .GroupBy(CreateKey)
            .Select(group => BuildOne(collectorId, group.Key, group.ToList()))
            .ToList();

    /// <summary>Adds newer observations of the same conversation.</summary>
    public static void Merge(ConnectionRecord existing, ConnectionRecord update)
    {
        // The start may be missing from the update, so keep the first opinion
        // about which side is the client.
        var sameDirection = existing.ClientIp == update.ClientIp && existing.ClientPort == update.ClientPort;

        existing.BytesToServer += sameDirection ? update.BytesToServer : update.BytesToClient;
        existing.BytesToClient += sameDirection ? update.BytesToClient : update.BytesToServer;
        existing.Packets += update.Packets;
        existing.Process ??= update.Process;
        existing.ServerName ??= sameDirection ? update.ServerName : null;
        existing.LastSeenUtc = Later(existing.LastSeenUtc, update.LastSeenUtc);

        if (update.State == ConnectionState.Closed)
            existing.State = ConnectionState.Closed;
        else if (existing.State == ConnectionState.Attempted && existing is { BytesToServer: > 0, BytesToClient: > 0 })
            existing.State = ConnectionState.Active;
    }

    private static string CreateKey(FlowRecord flow)
    {
        var source = $"{flow.SourceIp}|{flow.SourcePort}";
        var destination = $"{flow.DestinationIp}|{flow.DestinationPort}";

        return string.CompareOrdinal(source, destination) < 0
            ? $"{flow.Protocol}|{source}|{destination}"
            : $"{flow.Protocol}|{destination}|{source}";
    }

    private static ConnectionRecord BuildOne(int collectorId, string key, List<FlowRecord> flows)
    {
        // The side that sent a SYN is the client. Without one, assume servers
        // use the lower port number, as well-known services do.
        var fromClient = flows.Find(f => f.SynCount > 0)
            ?? flows.Find(f => f.SourcePort > f.DestinationPort);

        var (clientIp, clientPort, serverIp, serverPort) = fromClient is not null
            ? (fromClient.SourceIp, fromClient.SourcePort, fromClient.DestinationIp, fromClient.DestinationPort)
            : (flows[0].DestinationIp, flows[0].DestinationPort, flows[0].SourceIp, flows[0].SourcePort);

        var toServer = flows.Where(f => f.SourceIp == clientIp && f.SourcePort == clientPort).Sum(f => f.Bytes);
        var toClient = flows.Sum(f => f.Bytes) - toServer;

        return new ConnectionRecord
        {
            CollectorId = collectorId,
            Key = key,
            Protocol = flows[0].Protocol,
            ClientIp = clientIp,
            ClientPort = clientPort,
            ServerIp = serverIp,
            ServerPort = serverPort,
            BytesToServer = toServer,
            BytesToClient = toClient,
            Packets = flows.Sum(f => f.Packets),
            FirstSeenUtc = flows.Min(f => f.FirstSeenUtc),
            LastSeenUtc = flows.Max(f => f.LastSeenUtc),
            Process = flows.Find(f => f.Process is not null)?.Process,
            // The name belongs to the other side, which is the server only when this computer is the client.
            ServerName = flows.Find(f => f.RemoteName is not null && f.IsOutbound == (f.SourceIp == clientIp && f.SourcePort == clientPort))?.RemoteName,
            State = flows.Exists(f => f.FinCount + f.RstCount > 0) ? ConnectionState.Closed
                : toServer > 0 && toClient > 0 ? ConnectionState.Active
                : ConnectionState.Attempted
        };
    }

    private static DateTime Later(DateTime a, DateTime b) => a > b ? a : b;
}
