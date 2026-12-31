namespace NetworkManagement.Domain.Entities;

public class UdpPacket : NetworkPacket
{
    public int SourcePort { get; private set; }
    public int DestinationPort { get; private set; }
    public UdpPacket(
        string sourceIP,
        double sizeKB,
        int sourcePort,
        int destinationPort
    ) : base(sourceIP, sizeKB)
    {
        SourcePort = sourcePort;
        DestinationPort = destinationPort;
    }

    public override string GetPacketInfo()
    {
        return $"UDP | {SourceIP} | {SourcePort} -> {DestinationPort}";
    }

    public override string Protocol => "UDP";
}
