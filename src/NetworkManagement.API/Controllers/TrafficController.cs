using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using NetworkManagement.Application.Collectors;
using NetworkManagement.Application.Contracts;
using NetworkManagement.Application.Realtime;
using NetworkManagement.Application.Traffic;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.API.Controllers;

[Route("api/v1/traffic")]
public class TrafficController(ITrafficQueries queries) : PlatformController
{
    [HttpGet("overview")]
    public Task<TrafficOverview> Overview([FromQuery] TrafficQuery query, CancellationToken cancellationToken) =>
        CachedAsync(() => queries.GetOverviewAsync(query.ToFilter(), cancellationToken));

    [HttpGet("protocols")]
    public Task<List<ProtocolUsage>> Protocols([FromQuery] TrafficQuery query, CancellationToken cancellationToken) =>
        CachedAsync(() => queries.GetProtocolsAsync(query.ToFilter(), cancellationToken));

    [HttpGet("top-talkers")]
    public Task<List<AddressUsage>> TopTalkers(
        [FromQuery] TrafficQuery query, [Range(1, 100)] int count = 10, CancellationToken cancellationToken = default) =>
        CachedAsync(() => queries.GetTopSourcesAsync(query.ToFilter(), count, cancellationToken));

    [HttpGet("top-destinations")]
    public Task<List<AddressUsage>> TopDestinations(
        [FromQuery] TrafficQuery query, [Range(1, 100)] int count = 10, CancellationToken cancellationToken = default) =>
        CachedAsync(() => queries.GetTopDestinationsAsync(query.ToFilter(), count, cancellationToken));

    [HttpGet("top-ports")]
    public Task<List<PortUsage>> TopPorts(
        [FromQuery] TrafficQuery query, [Range(1, 100)] int count = 10, CancellationToken cancellationToken = default) =>
        CachedAsync(() => queries.GetTopPortsAsync(query.ToFilter(), count, cancellationToken));

    /// <summary>Programs on the collectors' computers that used the network most.</summary>
    [HttpGet("top-programs")]
    public Task<List<ProcessUsage>> TopPrograms(
        [FromQuery] TrafficQuery query, [Range(1, 100)] int count = 10, CancellationToken cancellationToken = default) =>
        CachedAsync(() => queries.GetTopProcessesAsync(query.ToFilter(), count, cancellationToken));

    [HttpGet("dns")]
    public Task<List<DnsUsage>> Dns(
        [FromQuery] TrafficQuery query, [Range(1, 100)] int count = 10, CancellationToken cancellationToken = default) =>
        CachedAsync(() => queries.GetTopDnsNamesAsync(query.ToFilter(), count, cancellationToken));

    [HttpGet("packet-sizes")]
    public Task<List<PacketSizeUsage>> PacketSizes([FromQuery] TrafficQuery query, CancellationToken cancellationToken) =>
        CachedAsync(() => queries.GetPacketSizesAsync(query.ToFilter(), cancellationToken));

    [HttpGet("history")]
    public Task<List<TrafficPoint>> History([FromQuery] TrafficQuery query, CancellationToken cancellationToken) =>
        CachedAsync(() =>
        {
            var (filter, bucket) = query.ToHistoryFilter(onlyComplete: true);
            return queries.GetHistoryAsync(filter, bucket, cancellationToken);
        });

    [HttpGet("flows")]
    public Task<PagedResult<FlowRow>> Flows(
        [FromQuery] TrafficQuery query, [FromQuery] PageQuery page, CancellationToken cancellationToken) =>
        queries.GetFlowsAsync(query.ToFilter(), page.ToRequest(), cancellationToken);
}

[Route("api/v1/bandwidth")]
public class BandwidthController(ITrafficQueries queries) : PlatformController
{
    [HttpGet("current")]
    public Task<List<BandwidthNow>> Current(CancellationToken cancellationToken) =>
        CachedAsync(() => queries.GetCurrentBandwidthAsync(cancellationToken));

    /// <summary>The last five minutes, one point per second.</summary>
    [HttpGet("live")]
    public IReadOnlyList<LiveHistory> Live([FromServices] LiveTraffic live) => live.GetAll();

    [HttpGet("history")]
    public Task<BandwidthHistory> History([FromQuery] TrafficQuery query, CancellationToken cancellationToken) =>
        CachedAsync(() =>
        {
            var (filter, bucket) = query.ToHistoryFilter();
            return queries.GetBandwidthHistoryAsync(filter, bucket, cancellationToken);
        });
}

[Route("api/v1/connections")]
public class ConnectionsController(ITrafficQueries queries, ISocketSnapshots sockets) : PlatformController
{
    /// <summary>Conversations seen in packets that have not ended yet.</summary>
    [HttpGet("active")]
    public Task<PagedResult<ConnectionRow>> Active(
        [FromQuery] TrafficQuery query, [FromQuery] PageQuery page, CancellationToken cancellationToken) =>
        GetAsync(query, page, null, true, cancellationToken);

    [HttpGet("history")]
    public Task<PagedResult<ConnectionRow>> History(
        [FromQuery] TrafficQuery query, [FromQuery] PageQuery page, ConnectionState? state, CancellationToken cancellationToken) =>
        GetAsync(query, page, state, false, cancellationToken);

    [HttpGet("frequency")]
    public Task<List<ConnectionPoint>> Frequency([FromQuery] TrafficQuery query, CancellationToken cancellationToken) =>
        CachedAsync(() =>
        {
            var (filter, bucket) = query.ToHistoryFilter(onlyComplete: true);
            return queries.GetConnectionFrequencyAsync(filter, bucket, cancellationToken);
        });

    /// <summary>TCP connections and listening ports as the collector's operating system reports them.</summary>
    [HttpGet("sockets")]
    public IReadOnlyDictionary<string, IReadOnlyList<SocketInfo>> Sockets() => sockets.GetAll();

    private Task<PagedResult<ConnectionRow>> GetAsync(
        TrafficQuery query, PageQuery page, ConnectionState? state, bool onlyOpen, CancellationToken cancellationToken)
    {
        var filter = query.ToFilter();
        return queries.GetConnectionsAsync(
            new ConnectionFilter(filter.FromUtc, filter.ToUtc, filter.CollectorId, filter.IpAddress, filter.Port, state, onlyOpen),
            page.ToRequest(), cancellationToken);
    }
}
