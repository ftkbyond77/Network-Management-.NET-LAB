using System.Net;
using NetworkManagement.Application.Contracts;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Application.Collection;

/// <summary>
/// Turns packets into flows, so the database stores hundreds of rows instead of
/// every packet. Not thread-safe: one reader adds packets and takes batches.
/// </summary>
public class FlowAggregator(int maxFlows, int maxDnsNames = 500, IProcessLookup? processes = null)
{
    private const int MaxHostNames = 5000;

    private readonly record struct FlowKey(
        IPAddress Source, IPAddress Destination, int SourcePort, int DestinationPort, TransportProtocol Protocol);

    private sealed class FlowTotals
    {
        public bool IsOutbound;
        public long Packets, Bytes;
        public int Syn, Fin, Rst;
        public DateTime First, Last;
    }

    private readonly Dictionary<FlowKey, FlowTotals> _flows = [];
    private readonly Dictionary<string, int> _dns = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<IPAddress, string> _hostNames = [];
    private readonly long[] _sizes = new long[4];
    private readonly long[] _protocolPackets = new long[4];
    private readonly long[] _protocolBytes = new long[4];
    private long _bytesIn, _bytesOut, _packetsIn, _packetsOut;
    private int _flowsOmitted;

    /// <summary>Addresses of the captured adapter. Packets sent from them are outbound.</summary>
    public IReadOnlySet<IPAddress> LocalAddresses { get; set; } = new HashSet<IPAddress>();

    public void Add(in CapturedPacket packet)
    {
        var outbound = LocalAddresses.Contains(packet.Source);

        if (outbound)
        {
            _bytesOut += packet.Length;
            _packetsOut++;
        }
        else
        {
            _bytesIn += packet.Length;
            _packetsIn++;
        }

        _protocolPackets[(int)packet.Protocol]++;
        _protocolBytes[(int)packet.Protocol] += packet.Length;
        _sizes[packet.Length switch { < 128 => 0, < 512 => 1, < 1024 => 2, _ => 3 }]++;

        if (packet.DnsQuery is { } name && (_dns.ContainsKey(name) || _dns.Count < maxDnsNames))
            _dns[name] = _dns.GetValueOrDefault(name) + 1;

        if (packet.DnsAnswer is { } answer)
        {
            // Starting again is simpler than finding the oldest, and names come back quickly.
            if (_hostNames.Count > MaxHostNames) _hostNames.Clear();
            foreach (var address in answer.Addresses) _hostNames[address] = answer.Name;
        }

        var key = new FlowKey(
            packet.Source, packet.Destination, packet.SourcePort, packet.DestinationPort, packet.Protocol);

        if (!_flows.TryGetValue(key, out var flow))
        {
            if (_flows.Count >= maxFlows)
            {
                _flowsOmitted++;
                return;
            }

            _flows[key] = flow = new FlowTotals { IsOutbound = outbound, First = packet.TimeUtc };
        }

        flow.Packets++;
        flow.Bytes += packet.Length;
        flow.Last = packet.TimeUtc;

        // SYN+ACK is the answer to a connection attempt, not an attempt.
        if ((packet.Flags & (TcpFlags.Syn | TcpFlags.Ack)) == TcpFlags.Syn) flow.Syn++;
        if (packet.Flags.HasFlag(TcpFlags.Fin)) flow.Fin++;
        if (packet.Flags.HasFlag(TcpFlags.Rst)) flow.Rst++;
    }

    /// <summary>Returns the totals so far and starts again from zero.</summary>
    public TrafficBatch TakeBatch(
        string collectorName, string interfaceName, DateTime windowStartUtc, TimeSpan duration, long dropped)
    {
        var batch = new TrafficBatch
        {
            BatchId = Guid.NewGuid(),
            CollectorName = collectorName,
            InterfaceName = interfaceName,
            WindowStartUtc = windowStartUtc,
            DurationMs = duration.TotalMilliseconds,
            BytesIn = _bytesIn,
            BytesOut = _bytesOut,
            PacketsIn = _packetsIn,
            PacketsOut = _packetsOut,
            PacketsDropped = dropped,
            Sizes = new PacketSizes(_sizes[0], _sizes[1], _sizes[2], _sizes[3]),
            FlowsOmitted = _flowsOmitted,
            Flows = _flows.Select(f => new FlowRecord(
                f.Key.Source.ToString(), f.Key.Destination.ToString(),
                f.Key.SourcePort, f.Key.DestinationPort, f.Key.Protocol,
                f.Value.IsOutbound, f.Value.Packets, f.Value.Bytes,
                f.Value.Syn, f.Value.Fin, f.Value.Rst,
                f.Value.First, f.Value.Last,
                FindProcess(f.Key),
                _hostNames.GetValueOrDefault(f.Value.IsOutbound ? f.Key.Destination : f.Key.Source))).ToList(),
            Protocols = Enum.GetValues<TransportProtocol>()
                .Where(p => _protocolPackets[(int)p] > 0)
                .Select(p => new ProtocolTotal(p, _protocolPackets[(int)p], _protocolBytes[(int)p]))
                .ToList(),
            DnsQueries = _dns.Select(d => new DnsQueryTotal(d.Key, d.Value)).ToList()
        };

        _flows.Clear();
        _dns.Clear();
        Array.Clear(_sizes);
        Array.Clear(_protocolPackets);
        Array.Clear(_protocolBytes);
        _bytesIn = _bytesOut = _packetsIn = _packetsOut = 0;
        _flowsOmitted = 0;

        return batch;
    }

    private string? FindProcess(in FlowKey flow) =>
        LocalAddresses.Contains(flow.Source) ? processes?.Find(flow.Protocol, flow.SourcePort)
        : LocalAddresses.Contains(flow.Destination) ? processes?.Find(flow.Protocol, flow.DestinationPort)
        : null;
}
