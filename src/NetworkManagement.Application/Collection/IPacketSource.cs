using System.Threading.Channels;
using NetworkManagement.Application.Contracts;

namespace NetworkManagement.Application.Collection;

/// <param name="Promiscuous">Also reads packets for other computers, where the network delivers them.</param>
public record CaptureSettings(string InterfaceName, string? Filter, bool Promiscuous = false);

/// <summary>Where packets come from. Add a new collection technology by implementing this.</summary>
public interface IPacketSource
{
    IReadOnlyList<InterfaceInfo> GetInterfaces();

    /// <summary>
    /// Writes packets until cancelled. When the channel is full the packet is
    /// counted as dropped, so a slow reader can never use up the memory.
    /// </summary>
    Task CaptureAsync(
        CaptureSettings settings,
        ChannelWriter<CapturedPacket> output,
        CaptureCounters counters,
        CancellationToken cancellationToken);
}

public class CaptureCounters
{
    private long _dropped;

    public long Dropped => Interlocked.Read(ref _dropped);

    public void AddDropped(long count = 1) => Interlocked.Add(ref _dropped, count);
}
