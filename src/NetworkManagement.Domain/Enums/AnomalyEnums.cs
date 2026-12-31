namespace NetworkManagement.Domain.Enums;

public enum AnomalyType
{
    TrafficSpike,
    HighBandwidth,
    PortScan,
    ConnectionFrequency,
    UnansweredConnections,
    ProtocolDistribution
}

public enum AnomalySeverity
{
    Low,
    Medium,
    High
}
