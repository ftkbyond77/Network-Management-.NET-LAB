namespace NetworkManagement.Models;

public class NetworkMonitoringOptions
{
    public int IntervalSeconds { get; set; }
    public int TimeoutSeconds { get; set; }
    public int MaxConcurrentDevices { get; set; }
    public List<string> Devices { get; set; } = [];
}