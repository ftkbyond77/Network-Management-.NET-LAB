using NetworkManagement.Models;

namespace NetworkManagement.Interfaces;

public interface IPacketAnalyzer
{
    double CalculateTotalTraffic(List<NetworkPacket> packets);
    double CalculateAveragePacketSize(List<NetworkPacket> packets);
    int CountUniqueIPs(List<NetworkPacket> packets);
}