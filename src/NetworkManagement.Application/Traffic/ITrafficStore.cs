using NetworkManagement.Application.Contracts;
using NetworkManagement.Domain.Entities;

namespace NetworkManagement.Application.Traffic;

public interface ITrafficStore
{
    /// <returns>The saved totals, or null when this batch was already saved.</returns>
    Task<TrafficSnapshot?> SaveAsync(TrafficBatch batch, CancellationToken cancellationToken);

    /// <summary>Marks quiet conversations as timed out.</summary>
    Task<int> CloseIdleConnectionsAsync(DateTime lastSeenBeforeUtc, CancellationToken cancellationToken);
}

public interface ITrafficQueries
{
    Task<TrafficOverview> GetOverviewAsync(TrafficFilter filter, CancellationToken cancellationToken);
    Task<List<ProtocolUsage>> GetProtocolsAsync(TrafficFilter filter, CancellationToken cancellationToken);
    Task<List<AddressUsage>> GetTopSourcesAsync(TrafficFilter filter, int count, CancellationToken cancellationToken);
    Task<List<AddressUsage>> GetTopDestinationsAsync(TrafficFilter filter, int count, CancellationToken cancellationToken);
    Task<List<PortUsage>> GetTopPortsAsync(TrafficFilter filter, int count, CancellationToken cancellationToken);
    Task<List<InterfaceUsage>> GetInterfacesAsync(TrafficFilter filter, CancellationToken cancellationToken);
    Task<List<PacketSizeUsage>> GetPacketSizesAsync(TrafficFilter filter, CancellationToken cancellationToken);
    Task<List<ProcessUsage>> GetTopProcessesAsync(TrafficFilter filter, int count, CancellationToken cancellationToken);
    Task<List<DnsUsage>> GetTopDnsNamesAsync(TrafficFilter filter, int count, CancellationToken cancellationToken);
    Task<List<TrafficPoint>> GetHistoryAsync(TrafficFilter filter, int bucketSeconds, CancellationToken cancellationToken);
    Task<PagedResult<FlowRow>> GetFlowsAsync(TrafficFilter filter, PageRequest page, CancellationToken cancellationToken);

    Task<List<BandwidthNow>> GetCurrentBandwidthAsync(CancellationToken cancellationToken);
    Task<BandwidthHistory> GetBandwidthHistoryAsync(TrafficFilter filter, int bucketSeconds, CancellationToken cancellationToken);

    Task<PagedResult<ConnectionRow>> GetConnectionsAsync(ConnectionFilter filter, PageRequest page, CancellationToken cancellationToken);
    Task<int> CountOpenConnectionsAsync(CancellationToken cancellationToken);
    Task<List<ConnectionPoint>> GetConnectionFrequencyAsync(TrafficFilter filter, int bucketSeconds, CancellationToken cancellationToken);
}
