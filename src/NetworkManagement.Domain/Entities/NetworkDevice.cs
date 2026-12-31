using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Domain.Entities;

public class NetworkDevice
{
    public int Id { get; set; }

    public string IpAddress { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string DeviceType { get; set; } = "Unknown";

    public DeviceStatus Status { get; set; } = DeviceStatus.Unknown;

    public DateTime? LastCheckedUtc { get; set; }

    public double? LastRoundTripMs { get; set; }
}
