using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using NetworkManagement.Application.Traffic;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Domain.Enums;
using NetworkManagement.Infrastructure.Persistence;

namespace NetworkManagement.Infrastructure.TrafficAnalysis;

/// <summary>
/// Reports over stored traffic. SQL Server does the adding up. Totals come from
/// snapshots, which are complete and few; flows are used only when the filter
/// or the question needs addresses or ports.
/// </summary>
public class SqlTrafficQueries(PlatformDbContext db) : ITrafficQueries
{
    private static readonly TimeSpan CurrentWindow = TimeSpan.FromSeconds(30);

    public async Task<TrafficOverview> GetOverviewAsync(TrafficFilter filter, CancellationToken cancellationToken)
    {
        var flows = Flows(filter);

        var totals = NeedsFlows(filter)
            ? await flows.GroupBy(_ => 1).Select(g => new
            {
                Packets = g.Sum(f => f.Packets),
                BytesIn = g.Sum(f => f.IsOutbound ? 0 : f.Bytes),
                BytesOut = g.Sum(f => f.IsOutbound ? f.Bytes : 0),
                Dropped = 0L
            }).SingleOrDefaultAsync(cancellationToken)
            : await Snapshots(filter).GroupBy(_ => 1).Select(g => new
            {
                Packets = g.Sum(s => s.PacketsIn + s.PacketsOut),
                BytesIn = g.Sum(s => s.BytesIn),
                BytesOut = g.Sum(s => s.BytesOut),
                Dropped = g.Sum(s => s.PacketsDropped)
            }).SingleOrDefaultAsync(cancellationToken);

        var sources = flows.Select(f => f.SourceIp).Distinct();
        var destinations = flows.Select(f => f.DestinationIp).Distinct();

        var packets = totals?.Packets ?? 0;
        var bytesIn = totals?.BytesIn ?? 0;
        var bytesOut = totals?.BytesOut ?? 0;

        return new TrafficOverview(
            packets, bytesIn + bytesOut, bytesIn, bytesOut, totals?.Dropped ?? 0,
            await sources.CountAsync(cancellationToken),
            await destinations.CountAsync(cancellationToken),
            await sources.Union(destinations).CountAsync(cancellationToken),
            packets == 0 ? 0 : (double)(bytesIn + bytesOut) / packets);
    }

    public async Task<List<ProtocolUsage>> GetProtocolsAsync(TrafficFilter filter, CancellationToken cancellationToken)
    {
        if (NeedsFlows(filter))
        {
            return (await Flows(filter)
                    .GroupBy(f => f.Protocol)
                    .Select(g => new { g.Key, Packets = g.Sum(f => f.Packets), Bytes = g.Sum(f => f.Bytes) })
                    .ToListAsync(cancellationToken))
                .Select(g => new ProtocolUsage(g.Key, g.Packets, g.Bytes))
                .OrderByDescending(p => p.Bytes)
                .ToList();
        }

        var total = await Snapshots(filter).GroupBy(_ => 1).Select(g => new
        {
            TcpPackets = g.Sum(s => s.TcpPackets),
            TcpBytes = g.Sum(s => s.TcpBytes),
            UdpPackets = g.Sum(s => s.UdpPackets),
            UdpBytes = g.Sum(s => s.UdpBytes),
            IcmpPackets = g.Sum(s => s.IcmpPackets),
            IcmpBytes = g.Sum(s => s.IcmpBytes),
            OtherPackets = g.Sum(s => s.OtherPackets),
            OtherBytes = g.Sum(s => s.OtherBytes)
        }).SingleOrDefaultAsync(cancellationToken);

        if (total is null)
            return [];

        return new List<ProtocolUsage>
        {
            new(TransportProtocol.Tcp, total.TcpPackets, total.TcpBytes),
            new(TransportProtocol.Udp, total.UdpPackets, total.UdpBytes),
            new(TransportProtocol.Icmp, total.IcmpPackets, total.IcmpBytes),
            new(TransportProtocol.Other, total.OtherPackets, total.OtherBytes)
        }.Where(p => p.Packets > 0).OrderByDescending(p => p.Bytes).ToList();
    }

    public Task<List<AddressUsage>> GetTopSourcesAsync(
        TrafficFilter filter, int count, CancellationToken cancellationToken) =>
        GetTopAddressesAsync(filter, f => f.SourceIp, count, cancellationToken);

    public Task<List<AddressUsage>> GetTopDestinationsAsync(
        TrafficFilter filter, int count, CancellationToken cancellationToken) =>
        GetTopAddressesAsync(filter, f => f.DestinationIp, count, cancellationToken);

    public async Task<List<PortUsage>> GetTopPortsAsync(
        TrafficFilter filter, int count, CancellationToken cancellationToken)
    {
        // Each flow has a client port and a service port. The service normally
        // has the lower number, so both directions count towards it.
        var ports = await Flows(filter)
            .Where(f => f.Protocol == TransportProtocol.Tcp || f.Protocol == TransportProtocol.Udp)
            .GroupBy(f => new
            {
                Port = f.SourcePort < f.DestinationPort ? f.SourcePort : f.DestinationPort,
                f.Protocol
            })
            .Select(g => new { g.Key.Port, g.Key.Protocol, Packets = g.Sum(f => f.Packets), Bytes = g.Sum(f => f.Bytes) })
            .OrderByDescending(p => p.Bytes)
            .Take(count)
            .ToListAsync(cancellationToken);

        return ports
            .Select(p => new PortUsage(p.Port, p.Protocol, WellKnownPorts.Find(p.Port), p.Packets, p.Bytes))
            .ToList();
    }

    public Task<List<InterfaceUsage>> GetInterfacesAsync(TrafficFilter filter, CancellationToken cancellationToken) =>
        (from total in
             from s in Snapshots(filter)
             group s by new { s.CollectorId, s.InterfaceName } into g
             select new
             {
                 g.Key.CollectorId,
                 g.Key.InterfaceName,
                 BytesIn = g.Sum(s => s.BytesIn),
                 BytesOut = g.Sum(s => s.BytesOut),
                 Packets = g.Sum(s => s.PacketsIn + s.PacketsOut)
             }
         join collector in db.Collectors on total.CollectorId equals collector.Id
         orderby total.BytesIn + total.BytesOut descending
         select new InterfaceUsage(
             total.CollectorId, collector.Name, total.InterfaceName,
             collector.Interfaces.Where(i => i.Name == total.InterfaceName).Select(i => i.Description).FirstOrDefault(),
             total.BytesIn, total.BytesOut, total.Packets))
        .ToListAsync(cancellationToken);

    public async Task<List<PacketSizeUsage>> GetPacketSizesAsync(TrafficFilter filter, CancellationToken cancellationToken)
    {
        var total = await Snapshots(filter).GroupBy(_ => 1).Select(g => new
        {
            A = g.Sum(s => s.SizeUpTo127),
            B = g.Sum(s => s.SizeUpTo511),
            C = g.Sum(s => s.SizeUpTo1023),
            D = g.Sum(s => s.SizeLarger)
        }).SingleOrDefaultAsync(cancellationToken);

        return total is null
            ? []
            : [new("0-127", total.A), new("128-511", total.B), new("512-1023", total.C), new("1024+", total.D)];
    }

    public async Task<List<ProcessUsage>> GetTopProcessesAsync(
        TrafficFilter filter, int count, CancellationToken cancellationToken) =>
        (await Flows(filter)
            .Where(f => f.Process != null)
            .GroupBy(f => f.Process!)
            .Select(g => new
            {
                g.Key,
                BytesIn = g.Sum(f => f.IsOutbound ? 0 : f.Bytes),
                BytesOut = g.Sum(f => f.IsOutbound ? f.Bytes : 0),
                Packets = g.Sum(f => f.Packets)
            })
            .OrderByDescending(p => p.BytesIn + p.BytesOut)
            .Take(count)
            .ToListAsync(cancellationToken))
        .Select(p => new ProcessUsage(p.Key, p.BytesIn, p.BytesOut, p.Packets))
        .ToList();

    public Task<List<DnsUsage>> GetTopDnsNamesAsync(
        TrafficFilter filter, int count, CancellationToken cancellationToken) =>
        db.DnsQueries.AsNoTracking()
            .Where(d => d.TimeUtc >= filter.FromUtc && d.TimeUtc < filter.ToUtc)
            .Where(d => filter.CollectorId == null || d.CollectorId == filter.CollectorId)
            .GroupBy(d => d.Name)
            .Select(g => new { g.Key, Queries = g.Sum(d => (long)d.Count) })
            .OrderByDescending(d => d.Queries)
            .Take(count)
            .Select(d => new DnsUsage(d.Key, d.Queries))
            .ToListAsync(cancellationToken);

    public async Task<List<TrafficPoint>> GetHistoryAsync(
        TrafficFilter filter, int bucketSeconds, CancellationToken cancellationToken)
    {
        var from = filter.FromUtc;

        var buckets = NeedsFlows(filter)
            ? await Flows(filter)
                .GroupBy(f => EF.Functions.DateDiffSecond(from, f.TimeUtc) / bucketSeconds)
                .Select(g => new
                {
                    g.Key,
                    Tcp = g.Sum(f => f.Protocol == TransportProtocol.Tcp ? f.Bytes : 0),
                    Udp = g.Sum(f => f.Protocol == TransportProtocol.Udp ? f.Bytes : 0),
                    Icmp = g.Sum(f => f.Protocol == TransportProtocol.Icmp ? f.Bytes : 0),
                    Other = g.Sum(f => f.Protocol == TransportProtocol.Other ? f.Bytes : 0)
                }).ToListAsync(cancellationToken)
            : await Snapshots(filter)
                .GroupBy(s => EF.Functions.DateDiffSecond(from, s.TimeUtc) / bucketSeconds)
                .Select(g => new
                {
                    g.Key,
                    Tcp = g.Sum(s => s.TcpBytes),
                    Udp = g.Sum(s => s.UdpBytes),
                    Icmp = g.Sum(s => s.IcmpBytes),
                    Other = g.Sum(s => s.OtherBytes)
                }).ToListAsync(cancellationToken);

        return buckets
            .OrderBy(b => b.Key)
            .Select(b => new TrafficPoint(from.AddSeconds((double)b.Key * bucketSeconds), b.Tcp, b.Udp, b.Icmp, b.Other))
            .ToList();
    }

    public async Task<PagedResult<FlowRow>> GetFlowsAsync(
        TrafficFilter filter, PageRequest page, CancellationToken cancellationToken)
    {
        var flows = Flows(filter);
        var sorted = page.Sort switch
        {
            "bytes" => Order(flows, f => f.Bytes, page.Descending),
            "packets" => Order(flows, f => f.Packets, page.Descending),
            _ => Order(flows, f => f.TimeUtc, page.Descending)
        };

        return new PagedResult<FlowRow>(
            await sorted.ThenBy(f => f.Id)
                .Skip((page.Page - 1) * page.PageSize).Take(page.PageSize)
                .Select(f => new FlowRow(
                    f.TimeUtc, f.SourceIp, f.SourcePort, f.DestinationIp, f.DestinationPort,
                    f.Protocol, f.IsOutbound, f.Packets, f.Bytes, f.Process))
                .ToListAsync(cancellationToken),
            page.Page, page.PageSize, await flows.LongCountAsync(cancellationToken));
    }

    public async Task<List<BandwidthNow>> GetCurrentBandwidthAsync(CancellationToken cancellationToken)
    {
        var since = DateTime.UtcNow - CurrentWindow;

        var recent = await (
            from s in db.TrafficSnapshots.AsNoTracking()
            join c in db.Collectors on s.CollectorId equals c.Id
            where s.TimeUtc >= since
            select new { Snapshot = s, c.Name }).ToListAsync(cancellationToken);

        return recent
            .GroupBy(r => new { r.Snapshot.CollectorId, r.Snapshot.InterfaceName })
            .Select(g => g.MaxBy(r => r.Snapshot.TimeUtc)!)
            .Select(r => new BandwidthNow(
                r.Snapshot.CollectorId, r.Name, r.Snapshot.InterfaceName, r.Snapshot.TimeUtc,
                BandwidthCalculator.BitsPerSecond(r.Snapshot.BytesIn, r.Snapshot.DurationMs),
                BandwidthCalculator.BitsPerSecond(r.Snapshot.BytesOut, r.Snapshot.DurationMs)))
            .ToList();
    }

    public async Task<BandwidthHistory> GetBandwidthHistoryAsync(
        TrafficFilter filter, int bucketSeconds, CancellationToken cancellationToken)
    {
        var from = filter.FromUtc;

        // Group by adapter first. Two adapters measured at the same time add up
        // in bits per second, but their durations must not.
        var parts = await Snapshots(filter)
            .GroupBy(s => new
            {
                Bucket = EF.Functions.DateDiffSecond(from, s.TimeUtc) / bucketSeconds,
                s.CollectorId,
                s.InterfaceName
            })
            .Select(g => new
            {
                g.Key.Bucket,
                BytesIn = g.Sum(s => s.BytesIn),
                BytesOut = g.Sum(s => s.BytesOut),
                DurationMs = g.Sum(s => s.DurationMs),
                Peak = g.Max(s => s.DurationMs > 0 ? (s.BytesIn + s.BytesOut) * 8000.0 / s.DurationMs : 0)
            })
            .ToListAsync(cancellationToken);

        var points = parts
            .GroupBy(p => p.Bucket)
            .OrderBy(g => g.Key)
            .Select(g => new BandwidthPoint(
                from.AddSeconds((double)g.Key * bucketSeconds),
                g.Sum(p => BandwidthCalculator.BitsPerSecond(p.BytesIn, p.DurationMs)),
                g.Sum(p => BandwidthCalculator.BitsPerSecond(p.BytesOut, p.DurationMs))))
            .ToList();

        return new BandwidthHistory(
            points,
            points.Count == 0 ? 0 : points.Average(p => p.BitsInPerSecond + p.BitsOutPerSecond),
            parts.Count == 0 ? 0 : parts.Max(p => p.Peak),
            bucketSeconds);
    }

    public async Task<PagedResult<ConnectionRow>> GetConnectionsAsync(
        ConnectionFilter filter, PageRequest page, CancellationToken cancellationToken)
    {
        var query = db.Connections.AsNoTracking()
            .Where(c => c.LastSeenUtc >= filter.FromUtc && c.FirstSeenUtc < filter.ToUtc);

        if (filter.OnlyOpen) query = query.Where(IsOpen);
        if (filter.State is { } state) query = query.Where(c => c.State == state);
        if (filter.CollectorId is { } collector) query = query.Where(c => c.CollectorId == collector);
        if (filter.IpAddress is { } ip) query = query.Where(c => c.ClientIp == ip || c.ServerIp == ip);
        if (filter.Port is { } port) query = query.Where(c => c.ClientPort == port || c.ServerPort == port);

        var sorted = page.Sort switch
        {
            "bytes" => Order(query, c => c.BytesToClient + c.BytesToServer, page.Descending),
            "started" => Order(query, c => c.FirstSeenUtc, page.Descending),
            _ => Order(query, c => c.LastSeenUtc, page.Descending)
        };

        return new PagedResult<ConnectionRow>(
            await sorted.ThenBy(c => c.Id)
                .Skip((page.Page - 1) * page.PageSize).Take(page.PageSize)
                .Select(c => new ConnectionRow(
                    c.Id, c.Protocol, c.ClientIp, c.ClientPort, c.ServerIp, c.ServerPort, c.State,
                    c.FirstSeenUtc, c.LastSeenUtc,
                    EF.Functions.DateDiffMillisecond(c.FirstSeenUtc, c.LastSeenUtc) / 1000.0,
                    c.BytesToServer, c.BytesToClient, c.Process, c.ServerName))
                .ToListAsync(cancellationToken),
            page.Page, page.PageSize, await query.LongCountAsync(cancellationToken));
    }

    public Task<int> CountOpenConnectionsAsync(CancellationToken cancellationToken) =>
        db.Connections.CountAsync(IsOpen, cancellationToken);

    public async Task<List<ConnectionPoint>> GetConnectionFrequencyAsync(
        TrafficFilter filter, int bucketSeconds, CancellationToken cancellationToken)
    {
        var from = filter.FromUtc;

        return (await db.Connections
                .Where(c => c.FirstSeenUtc >= from && c.FirstSeenUtc < filter.ToUtc)
                .Where(c => filter.CollectorId == null || c.CollectorId == filter.CollectorId)
                .GroupBy(c => EF.Functions.DateDiffSecond(from, c.FirstSeenUtc) / bucketSeconds)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken))
            .OrderBy(g => g.Key)
            .Select(g => new ConnectionPoint(from.AddSeconds((double)g.Key * bucketSeconds), g.Count))
            .ToList();
    }

    private static readonly Expression<Func<ConnectionRecord, bool>> IsOpen =
        c => c.State == ConnectionState.Active || c.State == ConnectionState.Attempted;

    private static bool NeedsFlows(TrafficFilter filter) =>
        filter.Protocol is not null || filter.IpAddress is not null || filter.Port is not null;

    private async Task<List<AddressUsage>> GetTopAddressesAsync(
        TrafficFilter filter, Expression<Func<NetworkFlow, string>> address, int count, CancellationToken cancellationToken)
    {
        var top = await Flows(filter)
            .GroupBy(address)
            .Select(g => new { IpAddress = g.Key, Packets = g.Sum(f => f.Packets), Bytes = g.Sum(f => f.Bytes) })
            .OrderByDescending(a => a.Bytes)
            .Take(count)
            .ToListAsync(cancellationToken);

        var addresses = top.Select(a => a.IpAddress).ToList();
        var names = await db.Devices
            .Where(d => addresses.Contains(d.IpAddress))
            .ToDictionaryAsync(d => d.IpAddress, d => d.Name, cancellationToken);

        return top
            .Select(a => new AddressUsage(a.IpAddress, names.GetValueOrDefault(a.IpAddress), a.Packets, a.Bytes))
            .ToList();
    }

    private IQueryable<TrafficSnapshot> Snapshots(TrafficFilter filter)
    {
        var query = db.TrafficSnapshots.AsNoTracking()
            .Where(s => s.TimeUtc >= filter.FromUtc && s.TimeUtc < filter.ToUtc);

        if (filter.CollectorId is { } collector) query = query.Where(s => s.CollectorId == collector);
        if (filter.InterfaceName is { } name) query = query.Where(s => s.InterfaceName == name);

        return query;
    }

    private IQueryable<NetworkFlow> Flows(TrafficFilter filter)
    {
        var query = db.Flows.AsNoTracking()
            .Where(f => f.TimeUtc >= filter.FromUtc && f.TimeUtc < filter.ToUtc);

        if (filter.CollectorId is { } collector) query = query.Where(f => f.CollectorId == collector);
        if (filter.InterfaceName is { } name) query = query.Where(f => f.InterfaceName == name);
        if (filter.Protocol is { } protocol) query = query.Where(f => f.Protocol == protocol);
        if (filter.IpAddress is { } ip) query = query.Where(f => f.SourceIp == ip || f.DestinationIp == ip);
        if (filter.Port is { } port) query = query.Where(f => f.SourcePort == port || f.DestinationPort == port);

        return query;
    }

    private static IOrderedQueryable<T> Order<T, TKey>(
        IQueryable<T> query, Expression<Func<T, TKey>> by, bool descending) =>
        descending ? query.OrderByDescending(by) : query.OrderBy(by);
}
