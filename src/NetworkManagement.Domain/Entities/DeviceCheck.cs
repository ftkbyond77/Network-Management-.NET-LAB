using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Domain.Entities;

/// <summary>One entry in a device's availability history.</summary>
public class DeviceCheck
{
    public long Id { get; set; }
    public int DeviceId { get; set; }
    public DateTime TimeUtc { get; set; }
    public DeviceStatus Status { get; set; }
    public double? RoundTripMs { get; set; }
}
