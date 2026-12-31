using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Application.Models;

public record DeviceCheckResult(
    string IpAddress,
    DeviceStatus Status,
    TimeSpan? RoundTripTime = null
);
