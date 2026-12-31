using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using NetworkManagement.Application.Collection;
using NetworkManagement.Domain.Enums;
using NetworkManagement.Infrastructure.NetworkCollectors.PacketCapture;
using PacketDotNet;

namespace NetworkManagement.UnitTests;

public class PacketParserTests
{
    private static readonly DateTime Now = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly PhysicalAddress Mac = PhysicalAddress.Parse("02-00-00-00-00-01");

    private static byte[] Frame(Packet payload, string source = "10.0.0.1", string destination = "10.0.0.2")
    {
        var from = IPAddress.Parse(source);
        var to = IPAddress.Parse(destination);
        IPPacket ip = source.Contains(':') ? new IPv6Packet(from, to) : new IPv4Packet(from, to);
        ip.PayloadPacket = payload;
        var type = source.Contains(':') ? EthernetType.IPv6 : EthernetType.IPv4;
        return new EthernetPacket(Mac, Mac, type) { PayloadPacket = ip }.Bytes;
    }

    private static CapturedPacket? Parse(byte[] frame, int? wireLength = null) =>
        PacketParser.Parse(LinkLayers.Ethernet, frame, wireLength ?? frame.Length, Now);

    [Theory]
    [InlineData("10.0.0.1", "10.0.0.2")]
    [InlineData("fd00::1", "fd00::2")]
    public void Tcp_is_read_from_ipv4_and_ipv6(string source, string destination)
    {
        var packet = Parse(Frame(new TcpPacket(50000, 443) { Synchronize = true }, source, destination))!.Value;

        packet.Protocol.Should().Be(TransportProtocol.Tcp);
        packet.Source.ToString().Should().Be(source);
        packet.Destination.ToString().Should().Be(destination);
        (packet.SourcePort, packet.DestinationPort, packet.Flags).Should().Be((50000, 443, TcpFlags.Syn));
    }

    [Fact]
    public void Dns_question_is_read_from_udp()
    {
        var packet = Parse(Frame(new UdpPacket(5000, 53) { PayloadData = DnsQuestion("Example.com") }))!.Value;

        packet.Protocol.Should().Be(TransportProtocol.Udp);
        packet.DnsQuery.Should().Be("example.com");
    }

    [Fact]
    public void Size_is_the_size_on_the_wire_not_the_captured_part() =>
        Parse(Frame(new TcpPacket(1, 2)), wireLength: 1514)!.Value.Length.Should().Be(1514);

    [Fact]
    public void Damaged_packets_never_throw()
    {
        var frame = Frame(new UdpPacket(5000, 53) { PayloadData = DnsQuestion("example.com") });
        var random = new Random(1);

        for (var length = 0; length <= frame.Length; length++)
            FluentActions.Invoking(() => Parse(frame[..length])).Should().NotThrow();

        for (var i = 0; i < 20_000; i++)
        {
            var damaged = (byte[])frame.Clone();
            for (var change = 0; change < 4; change++)
                damaged[random.Next(damaged.Length)] = (byte)random.Next(256);

            FluentActions.Invoking(() => Parse(damaged)).Should().NotThrow();
        }
    }

    [Fact]
    public void Dns_answers_and_loops_are_ignored()
    {
        var answer = DnsQuestion("example.com");
        answer[2] |= 0x80;
        var pointer = DnsQuestion("example.com");
        pointer[12] = 0xC0;

        DnsQueryParser.ReadName(answer).Should().BeNull();
        DnsQueryParser.ReadName(pointer).Should().BeNull();
        DnsQueryParser.ReadName([]).Should().BeNull();
    }

    [Fact]
    public void Addresses_are_read_from_a_dns_answer()
    {
        var answer = DnsAnswer("www.Example.com", [203, 0, 113, 7]);
        var packet = Parse(Frame(new UdpPacket(53, 5000) { PayloadData = answer }))!.Value;

        packet.DnsQuery.Should().BeNull();
        packet.DnsAnswer!.Name.Should().Be("www.example.com");
        packet.DnsAnswer.Addresses.Should().ContainSingle().Which.ToString().Should().Be("203.0.113.7");

        for (var length = 0; length < answer.Length; length++)
            DnsAnswerParser.Read(answer.AsSpan(0, length)).Should().BeNull();
    }

    /// <summary>One alias (CNAME) and one address, with names as pointers like real servers write them.</summary>
    private static byte[] DnsAnswer(string name, byte[] address)
    {
        var message = DnsQuestion(name).ToList();
        message[2] |= 0x80;
        message[7] = 2;
        message.AddRange([0xC0, 12, 0, 5, 0, 1, 0, 0, 0, 60, 0, 2, 0xC0, 12]);
        message.AddRange([0xC0, 12, 0, 1, 0, 1, 0, 0, 0, 60, 0, 4, .. address]);
        return [.. message];
    }

    private static byte[] DnsQuestion(string name)
    {
        var message = new List<byte> { 0, 1, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0 };
        foreach (var label in name.Split('.'))
        {
            message.Add((byte)label.Length);
            message.AddRange(Encoding.ASCII.GetBytes(label));
        }
        message.AddRange([0, 0, 1, 0, 1]);
        return [.. message];
    }
}
