using System.Net.NetworkInformation;
using System.Threading.Channels;
using NetworkManagement.Application.Collection;
using NetworkManagement.Application.Contracts;
using SharpPcap;
using SharpPcap.LibPcap;

namespace NetworkManagement.Infrastructure.NetworkCollectors.PacketCapture;

/// <summary>Reads real packets through Npcap (Windows) or libpcap (Linux).</summary>
public class PcapPacketSource : IPacketSource
{
    // Enough for the headers and a DNS question. The rest of the payload is
    // never copied out of the driver.
    private const int SnapshotLength = 512;

    public IReadOnlyList<InterfaceInfo> GetInterfaces()
    {
        var system = NetworkInterface.GetAllNetworkInterfaces()
            .ToDictionary(n => n.Id, StringComparer.OrdinalIgnoreCase);

        return LibPcapLiveDeviceList.New()
            .Select(device =>
            {
                // Npcap names look like \Device\NPF_{id}; the id is also Windows' own.
                var id = device.Name[(device.Name.IndexOf('_') + 1)..];
                var match = system.GetValueOrDefault(id) ?? system.GetValueOrDefault(device.Name);

                return new InterfaceInfo(
                    device.Name,
                    match is null ? device.Description ?? device.Name : $"{match.Name} ({match.Description})",
                    device.Addresses
                        .Select(a => a.Addr?.ipAddress)
                        .Where(ip => ip is not null)
                        .Select(ip => WithoutScope(ip!.ToString()))
                        .Distinct()
                        .ToList(),
                    match is null || match.OperationalStatus == OperationalStatus.Up);
            })
            .ToList();
    }

    public async Task CaptureAsync(
        CaptureSettings settings,
        ChannelWriter<CapturedPacket> output,
        CaptureCounters counters,
        CancellationToken cancellationToken)
    {
        using var device = LibPcapLiveDeviceList.New().FirstOrDefault(d => d.Name == settings.InterfaceName)
            ?? throw new InvalidOperationException($"Network interface not found: {settings.InterfaceName}");

        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        device.OnPacketArrival += (_, capture) =>
        {
            var raw = capture.GetPacket();
            // raw.PacketLength is the length after cutting to SnapshotLength. The
            // header knows how long the packet really was, and bandwidth needs that.
            var wireLength = capture.Header is PcapHeader header ? (int)header.PacketLength : raw.PacketLength;
            var packet = PacketParser.Parse(
                raw.LinkLayerType, raw.Data, wireLength, raw.Timeval.Date.ToUniversalTime());

            if (packet is { } value && !output.TryWrite(value))
                counters.AddDropped();
        };

        device.OnCaptureStopped += (_, status) =>
        {
            if (status == CaptureStoppedEventStatus.ErrorWhileCapturing)
                stopped.TrySetException(new InvalidOperationException(
                    $"Capture stopped: {device.LastError}. The adapter may have been turned off."));
            else
                stopped.TrySetResult();
        };

        device.Open(new DeviceConfiguration
        {
            Mode = settings.Promiscuous ? DeviceModes.Promiscuous : DeviceModes.None,
            ReadTimeout = 500,
            Snaplen = SnapshotLength
        });

        if (!string.IsNullOrWhiteSpace(settings.Filter))
            device.Filter = settings.Filter;

        device.StartCapture();

        try
        {
            await stopped.Task.WaitAsync(cancellationToken);
        }
        finally
        {
            if (device.Statistics is { } statistics)
                counters.AddDropped(statistics.DroppedPackets);

            device.StopCapture();
        }
    }

    // "fe80::1%12" ends with a local adapter number that packets do not carry.
    private static string WithoutScope(string address) => address.Split('%')[0];
}
