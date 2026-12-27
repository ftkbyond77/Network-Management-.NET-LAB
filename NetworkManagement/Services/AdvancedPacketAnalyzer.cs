using NetworkManagement.Interfaces;
using NetworkManagement.Models;

namespace NetworkManagement.Services;

public class AdvancedPacketAnalyzer : IPacketAnalyzer
{
    public double CalculateTotalTraffic(List<NetworkPacket> packets)
    {
        return packets.Sum(p => p.SizeKB);
    }

    public double CalculateAveragePacketSize(List<NetworkPacket> packets)
    {
        if (packets.Count == 0)
            return 0;

        return packets.Average(p => p.SizeKB);
    }

    public int CountUniqueIPs(List<NetworkPacket> packets)
    {
        return packets
            .Select(p => p.SourceIP)
            .Distinct()
            .Count();
    }
}