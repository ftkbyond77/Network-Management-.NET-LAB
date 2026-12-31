namespace NetworkManagement.Domain.Entities;

public abstract class NetworkPacket
{
    public string SourceIP { get; private set; }
    public double SizeKB { get; private set; }
    public abstract string Protocol { get; }
    public NetworkPacket(string sourceIP, double sizeKB)
    {
        if (string.IsNullOrWhiteSpace(sourceIP))
            throw new ArgumentException("Source IP is required.");

        if (sizeKB < 0)
            throw new ArgumentOutOfRangeException(nameof(sizeKB));

        SourceIP = sourceIP;
        SizeKB = sizeKB;
    }

    public abstract string GetPacketInfo();
}