using NetworkManagement.Domain.Entities;

namespace NetworkManagement.Application.Interfaces;

public interface IPacketAnalyzer
{
    double CalculateTotalTraffic(List<NetworkPacket> packets);
    double CalculateAveragePacketSize(List<NetworkPacket> packets);
    int CountUniqueIPs(List<NetworkPacket> packets);
}