using System.Diagnostics;
using System.Net;
using NetworkManagement.Application.Collection;
using NetworkManagement.Application.Contracts;

namespace NetworkManagement.Worker;

/// <summary>Collects one second of traffic, with a few of its packets, for open dashboards.</summary>
public class LiveWindow(
    string collectorName, string interfaceName, IReadOnlySet<IPAddress> localAddresses, IProcessLookup processes)
{
    private const int MaxPackets = 25;
    private static readonly TimeSpan Length = TimeSpan.FromSeconds(1);

    private readonly FlowAggregator _aggregator = new(500, processes: processes) { LocalAddresses = localAddresses };
    private readonly Queue<CapturedPacket> _newest = new(MaxPackets);
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private DateTime _start = DateTime.UtcNow;

    public bool IsOver => _clock.Elapsed >= Length;

    public void Add(in CapturedPacket packet)
    {
        _aggregator.Add(packet);
        if (_newest.Count == MaxPackets) _newest.Dequeue();
        _newest.Enqueue(packet);
    }

    /// <summary>Returns the finished second and starts the next.</summary>
    public LiveSample Take()
    {
        var sample = LiveSample.From(
            _aggregator.TakeBatch(collectorName, interfaceName, _start, _clock.Elapsed, 0),
            _newest.Select(p => new LivePacket(
                p.TimeUtc, p.Source.ToString(), p.SourcePort, p.Destination.ToString(), p.DestinationPort,
                p.Protocol, p.Length, Describe(p))).ToList());

        _newest.Clear();
        _start = DateTime.UtcNow;
        _clock.Restart();
        return sample;
    }

    private static string? Describe(in CapturedPacket packet) =>
        packet.DnsQuery is { } name ? $"Asks for {name}"
        : packet.DnsAnswer is { } answer ? $"Answer for {answer.Name}"
        : packet.Flags != TcpFlags.None ? packet.Flags.ToString().ToUpperInvariant()
        : null;
}
