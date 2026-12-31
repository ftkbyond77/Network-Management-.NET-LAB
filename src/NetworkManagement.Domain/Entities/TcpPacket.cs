namespace NetworkManagement.Domain.Entities;

public class TcpPacket : NetworkPacket
{
    public override string Protocol => "TCP";

    public int SourcePort { get; private set; }
    public int DestinationPort { get; private set; }
    public string Flags { get; private set; }

    public TcpPacket(
        string sourceIP,
        double sizeKB,
        int sourcePort,
        int destinationPort,
        string flags
    ) : base(sourceIP, sizeKB)
    {
        SourcePort = sourcePort;
        DestinationPort = destinationPort;
        Flags = flags;
    }

    public override string GetPacketInfo()
    {
        return $"TCP | {SourceIP} | {SourcePort} -> {DestinationPort} | {Flags}";
    }

}
