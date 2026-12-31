using System.Collections.Concurrent;
using NetworkManagement.Application.Contracts;

namespace NetworkManagement.Application.Realtime;

/// <summary>One second in the live charts.</summary>
public record LivePoint(
    DateTime TimeUtc, double BitsInPerSecond, double BitsOutPerSecond, double PacketsPerSecond,
    long TcpBytes, long UdpBytes, long IcmpBytes, long OtherBytes);

public record LiveNotice(
    int CollectorId, string InterfaceName, LivePoint Point, int ActiveFlows,
    IReadOnlyList<LiveFlow> TopFlows, IReadOnlyList<LivePacket> LastPackets);

public record LiveHistory(int CollectorId, IReadOnlyList<LivePoint> Points);

/// <summary>The last minutes in memory, so a page that opens now does not start empty.</summary>
public class LiveTraffic
{
    private const int MaxPoints = 300;
    private readonly ConcurrentDictionary<int, Queue<LivePoint>> _points = new();

    public LiveNotice Add(int collectorId, LiveSample sample)
    {
        var seconds = sample.DurationMs / 1000;
        var point = new LivePoint(
            sample.TimeUtc, sample.BytesIn * 8 / seconds, sample.BytesOut * 8 / seconds, sample.Packets / seconds,
            sample.TcpBytes, sample.UdpBytes, sample.IcmpBytes, sample.OtherBytes);

        var queue = _points.GetOrAdd(collectorId, _ => new Queue<LivePoint>());
        lock (queue)
        {
            queue.Enqueue(point);
            if (queue.Count > MaxPoints) queue.Dequeue();
        }

        return new LiveNotice(collectorId, sample.InterfaceName, point, sample.ActiveFlows, sample.TopFlows, sample.LastPackets);
    }

    public IReadOnlyList<LiveHistory> GetAll()
    {
        var oldest = DateTime.UtcNow.AddSeconds(-MaxPoints);

        return _points.Select(entry =>
        {
            lock (entry.Value)
                return new LiveHistory(entry.Key, entry.Value.Where(p => p.TimeUtc > oldest).ToList());
        }).Where(h => h.Points.Count > 0).ToList();
    }
}
