namespace NetworkManagement.Application.Models;

public record TrafficSummary(
    int TotalPackets,
    int UniqueIPs,
    double TotalTrafficKB,
    double AveragePacketKB
);
