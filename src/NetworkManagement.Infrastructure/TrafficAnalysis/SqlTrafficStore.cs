using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NetworkManagement.Application.Contracts;
using NetworkManagement.Application.Traffic;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Domain.Enums;
using NetworkManagement.Infrastructure.Persistence;

namespace NetworkManagement.Infrastructure.TrafficAnalysis;

public class SqlTrafficStore(PlatformDbContext db) : ITrafficStore
{
    public async Task<TrafficSnapshot?> SaveAsync(TrafficBatch batch, CancellationToken cancellationToken)
    {
        var collectorId = await db.Collectors
            .Where(c => c.Name == batch.CollectorName)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException(
                $"Collector '{batch.CollectorName}' has not sent a heartbeat yet.");

        if (await db.TrafficSnapshots.AnyAsync(s => s.BatchId == batch.BatchId, cancellationToken))
            return null;

        var snapshot = CreateSnapshot(collectorId, batch);
        db.TrafficSnapshots.Add(snapshot);

        db.Flows.AddRange(batch.Flows.Select(f => new NetworkFlow
        {
            CollectorId = collectorId,
            InterfaceName = batch.InterfaceName,
            TimeUtc = batch.WindowStartUtc,
            SourceIp = f.SourceIp,
            DestinationIp = f.DestinationIp,
            SourcePort = f.SourcePort,
            DestinationPort = f.DestinationPort,
            Protocol = f.Protocol,
            IsOutbound = f.IsOutbound,
            Packets = f.Packets,
            Bytes = f.Bytes,
            SynCount = f.SynCount,
            Process = f.Process
        }));

        db.DnsQueries.AddRange(batch.DnsQueries.Select(d => new DnsQueryCount
        {
            CollectorId = collectorId,
            TimeUtc = batch.WindowStartUtc,
            Name = d.Name,
            Count = d.Count
        }));

        await UpdateConnectionsAsync(collectorId, batch.Flows, cancellationToken);

        try
        {
            // One SaveChanges is one transaction: the whole batch or nothing.
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // The same batch arrived twice at the same moment.
            return null;
        }

        return snapshot;
    }

    public Task<int> CloseIdleConnectionsAsync(DateTime lastSeenBeforeUtc, CancellationToken cancellationToken) =>
        db.Connections
            .Where(c => (c.State == ConnectionState.Active || c.State == ConnectionState.Attempted)
                        && c.LastSeenUtc < lastSeenBeforeUtc)
            .ExecuteUpdateAsync(
                set => set.SetProperty(c => c.State, ConnectionState.TimedOut), cancellationToken);

    private async Task UpdateConnectionsAsync(
        int collectorId, IReadOnlyList<FlowRecord> flows, CancellationToken cancellationToken)
    {
        var observed = ConnectionBuilder.Build(collectorId, flows);
        var keys = observed.Select(c => c.Key).ToList();

        var open = (await db.Connections
                .Where(c => c.CollectorId == collectorId && keys.Contains(c.Key)
                            && (c.State == ConnectionState.Active || c.State == ConnectionState.Attempted))
                .ToListAsync(cancellationToken))
            .GroupBy(c => c.Key)
            .ToDictionary(g => g.Key, g => g.MaxBy(c => c.LastSeenUtc)!);

        foreach (var connection in observed)
        {
            if (open.TryGetValue(connection.Key, out var existing))
                ConnectionBuilder.Merge(existing, connection);
            else
                db.Connections.Add(connection);
        }
    }

    private static TrafficSnapshot CreateSnapshot(int collectorId, TrafficBatch batch)
    {
        var protocols = batch.Protocols.ToDictionary(p => p.Protocol);

        return new TrafficSnapshot
        {
            BatchId = batch.BatchId,
            CollectorId = collectorId,
            InterfaceName = batch.InterfaceName,
            TimeUtc = batch.WindowStartUtc,
            DurationMs = batch.DurationMs,
            BytesIn = batch.BytesIn,
            BytesOut = batch.BytesOut,
            PacketsIn = batch.PacketsIn,
            PacketsOut = batch.PacketsOut,
            PacketsDropped = batch.PacketsDropped,
            TcpBytes = Get(TransportProtocol.Tcp).Bytes,
            UdpBytes = Get(TransportProtocol.Udp).Bytes,
            IcmpBytes = Get(TransportProtocol.Icmp).Bytes,
            OtherBytes = Get(TransportProtocol.Other).Bytes,
            TcpPackets = Get(TransportProtocol.Tcp).Packets,
            UdpPackets = Get(TransportProtocol.Udp).Packets,
            IcmpPackets = Get(TransportProtocol.Icmp).Packets,
            OtherPackets = Get(TransportProtocol.Other).Packets,
            SizeUpTo127 = batch.Sizes.UpTo127,
            SizeUpTo511 = batch.Sizes.UpTo511,
            SizeUpTo1023 = batch.Sizes.UpTo1023,
            SizeLarger = batch.Sizes.Larger
        };

        ProtocolTotal Get(TransportProtocol protocol) =>
            protocols.GetValueOrDefault(protocol) ?? new ProtocolTotal(protocol, 0, 0);
    }
}
