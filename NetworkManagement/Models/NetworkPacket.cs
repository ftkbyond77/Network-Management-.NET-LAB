namespace NetworkManagement.Models;

public class NetworkPacket
{
    public string SourceIP { get; private set; } = string.Empty;
    public string Protocol { get; private set; } = string.Empty;
    public int DestinationPort { get; private set; }
    public double SizeKB { get; private set; }

    public NetworkPacket(
        string sourceIP,
        string protocol,
        int destinationPort,
        double sizeKB
    )
    {
        if (string.IsNullOrWhiteSpace(sourceIP))
            throw new ArgumentException("Source IP is required.");
        
        if (string.IsNullOrWhiteSpace(protocol))
            throw new ArgumentException("Protocol is required.");
        
        if (destinationPort < 0 || destinationPort > 65535)
            throw new ArgumentOutOfRangeException(nameof(destinationPort));
        
        if (sizeKB < 0)
            throw new ArgumentOutOfRangeException(nameof(sizeKB));

        SourceIP = sourceIP;
        Protocol = protocol;
        DestinationPort = destinationPort;
        SizeKB = sizeKB;
    }
}

