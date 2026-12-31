using System.Net;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Application.Collection;

[Flags]
public enum TcpFlags
{
    None = 0,
    Syn = 1,
    Ack = 2,
    Fin = 4,
    Rst = 8
}

/// <summary>
/// The parts of a packet the platform needs. The payload is never kept.
/// This is a struct because thousands are created every second.
/// </summary>
public readonly record struct CapturedPacket(
    DateTime TimeUtc,
    IPAddress Source,
    IPAddress Destination,
    TransportProtocol Protocol,
    int SourcePort,
    int DestinationPort,
    int Length,
    TcpFlags Flags = TcpFlags.None,
    string? DnsQuery = null,
    DnsAnswer? DnsAnswer = null
);
