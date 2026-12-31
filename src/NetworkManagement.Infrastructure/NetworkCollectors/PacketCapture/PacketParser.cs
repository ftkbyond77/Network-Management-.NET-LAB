using NetworkManagement.Application.Collection;
using NetworkManagement.Domain.Enums;
using PacketDotNet;

namespace NetworkManagement.Infrastructure.NetworkCollectors.PacketCapture;

public static class PacketParser
{
    private const int DnsPort = 53;

    /// <param name="wireLength">Size on the network; the captured data may be shorter.</param>
    /// <returns>Null for traffic without an IP header, such as ARP, and for damaged packets.</returns>
    public static CapturedPacket? Parse(LinkLayers linkLayer, byte[] data, int wireLength, DateTime timeUtc)
    {
        try
        {
            var ip = Packet.ParsePacket(linkLayer, data).Extract<IPPacket>();
            if (ip is null)
                return null;

            var packet = new CapturedPacket(
                timeUtc, ip.SourceAddress, ip.DestinationAddress, TransportProtocol.Other, 0, 0, wireLength);

            return ip.PayloadPacket switch
            {
                TcpPacket tcp => packet with
                {
                    Protocol = TransportProtocol.Tcp,
                    SourcePort = tcp.SourcePort,
                    DestinationPort = tcp.DestinationPort,
                    Flags = (tcp.Synchronize ? TcpFlags.Syn : 0)
                          | (tcp.Acknowledgment ? TcpFlags.Ack : 0)
                          | (tcp.Finished ? TcpFlags.Fin : 0)
                          | (tcp.Reset ? TcpFlags.Rst : 0)
                },
                UdpPacket udp => packet with
                {
                    Protocol = TransportProtocol.Udp,
                    SourcePort = udp.SourcePort,
                    DestinationPort = udp.DestinationPort,
                    DnsQuery = udp.DestinationPort == DnsPort && udp.PayloadData is { } payload
                        ? DnsQueryParser.ReadName(payload)
                        : null,
                    DnsAnswer = udp.SourcePort == DnsPort && udp.PayloadData is { } answer
                        ? DnsAnswerParser.Read(answer)
                        : null
                },
                IcmpV4Packet or IcmpV6Packet => packet with { Protocol = TransportProtocol.Icmp },
                _ => packet
            };
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException
            or IndexOutOfRangeException or NotImplementedException or OverflowException)
        {
            // Anyone on the network can send a damaged packet. It must not stop the capture.
            return null;
        }
    }
}
