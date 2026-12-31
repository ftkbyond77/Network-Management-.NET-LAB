using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;
using NetworkManagement.Application.Collection;
using NetworkManagement.Infrastructure.NetworkCollectors.PacketCapture;

namespace NetworkManagement.UnitTests;

/// <summary>Real capture on the loopback adapter. Needs Npcap; skip with --filter "Category!=Npcap".</summary>
[Trait("Category", "Npcap")]
public class PcapPacketSourceTests
{
    [Fact]
    public async Task A_packet_longer_than_the_snapshot_counts_with_its_full_length()
    {
        using var receiver = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var port = ((IPEndPoint)receiver.Client.LocalEndPoint!).Port;
        var packets = Channel.CreateUnbounded<CapturedPacket>();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var capture = new PcapPacketSource().CaptureAsync(
            new CaptureSettings(@"\Device\NPF_Loopback", $"udp port {port}"), packets.Writer, new CaptureCounters(), stop.Token);

        using var sender = new UdpClient();
        var sending = Task.Run(async () =>
        {
            // Repeats, because the capture needs a moment to start.
            while (!stop.IsCancellationRequested)
            {
                await sender.SendAsync(new byte[2000], new IPEndPoint(IPAddress.Loopback, port));
                await Task.Delay(100);
            }
        });

        var packet = await packets.Reader.ReadAsync(stop.Token);
        await stop.CancelAsync();
        await sending;
        await FluentActions.Awaiting(() => capture).Should().ThrowAsync<OperationCanceledException>();

        packet.DestinationPort.Should().Be(port);
        packet.Length.Should().BeGreaterThan(2000).And.BeLessThan(2100);
    }
}
