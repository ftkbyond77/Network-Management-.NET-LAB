using Microsoft.Extensions.Options;
using NetworkManagement.Application.Validators;

namespace NetworkManagement.Application.Configuration;

/// <summary>Reports every configuration problem at startup instead of failing later.</summary>
/// <param name="requireDevices">False when devices are kept in the database.</param>
public class NetworkMonitoringOptionsValidator(bool requireDevices = true) : IValidateOptions<NetworkMonitoringOptions>
{
    private const int MaxSeconds = 86_400;

    public ValidateOptionsResult Validate(string? name, NetworkMonitoringOptions options)
    {
        var errors = new List<string>();

        if (options.IntervalSeconds is < 1 or > MaxSeconds)
            errors.Add($"IntervalSeconds must be between 1 and {MaxSeconds}.");

        if (options.TimeoutSeconds is < 1 or > MaxSeconds)
            errors.Add($"TimeoutSeconds must be between 1 and {MaxSeconds}.");

        if (options.MaxConcurrentDevices < 1)
            errors.Add("MaxConcurrentDevices must be at least 1.");

        if (requireDevices && options.Devices.Count == 0)
            errors.Add("Devices must contain at least one device.");

        foreach (var device in options.Devices.Where(d => !IpAddressText.IsValid(d.IpAddress)))
            errors.Add($"Devices contains an invalid IP address: '{device.IpAddress}'.");

        foreach (var group in options.Devices.GroupBy(d => d.IpAddress).Where(g => g.Count() > 1))
            errors.Add($"Devices contains '{group.Key}' more than once.");

        return errors.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(errors);
    }
}
