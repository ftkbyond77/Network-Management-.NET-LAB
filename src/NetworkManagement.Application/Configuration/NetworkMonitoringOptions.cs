namespace NetworkManagement.Application.Configuration;

public class NetworkMonitoringOptions
{
    public const string SectionName = "NetworkMonitoring";

    /// <summary>Wait between rounds when running the watch command.</summary>
    public int IntervalSeconds { get; set; } = 5;

    /// <summary>How long to wait for one device to answer.</summary>
    public int TimeoutSeconds { get; set; } = 3;

    /// <summary>How many devices may be checked at the same time.</summary>
    public int MaxConcurrentDevices { get; set; } = 10;

    public List<MonitoredDeviceOptions> Devices { get; set; } = [];
}

public class MonitoredDeviceOptions
{
    public string IpAddress { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string DeviceType { get; set; } = "Unknown";
}
