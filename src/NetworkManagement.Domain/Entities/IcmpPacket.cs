namespace NetworkManagement.Domain.Entities;

public class IcmpPacket : NetworkPacket
{
    public string MessageType { get; private set; }
    public int Code { get; private set; }

    public IcmpPacket(
        string sourceIP,
        double sizeKB,
        string messageType,
        int code
    ) : base(sourceIP, sizeKB)
    {
        MessageType = messageType;
        Code = code;
    }

    public override string GetPacketInfo()
    {
        return $"ICMP | {SourceIP} | Type: {MessageType} | Code: {Code}";
    }

    public override string Protocol => "ICMP";
}
