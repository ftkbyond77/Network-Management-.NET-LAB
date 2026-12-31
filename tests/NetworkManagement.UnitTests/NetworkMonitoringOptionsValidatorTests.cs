using NetworkManagement.Application.Configuration;

namespace NetworkManagement.UnitTests;

public class NetworkMonitoringOptionsValidatorTests
{
    private static NetworkMonitoringOptions Valid() => new()
    {
        IntervalSeconds = 5,
        TimeoutSeconds = 3,
        MaxConcurrentDevices = 10,
        Devices = [new() { IpAddress = "192.168.1.1" }, new() { IpAddress = "::1" }]
    };

    private static IEnumerable<string> Failures(Action<NetworkMonitoringOptions> change)
    {
        var options = Valid();
        change(options);
        return new NetworkMonitoringOptionsValidator().Validate(null, options).Failures ?? [];
    }

    [Fact]
    public void Valid_settings_are_accepted() => Failures(_ => { }).Should().BeEmpty();

    [Fact]
    public void Numbers_out_of_range_are_rejected()
    {
        Failures(o => o.IntervalSeconds = 0).Should().ContainSingle(f => f.Contains("IntervalSeconds"));
        Failures(o => o.TimeoutSeconds = -1).Should().ContainSingle(f => f.Contains("TimeoutSeconds"));
        Failures(o => o.MaxConcurrentDevices = 0).Should().ContainSingle(f => f.Contains("MaxConcurrentDevices"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("router")]
    [InlineData("192.168.1.999")]
    [InlineData("1")]
    public void Bad_ip_addresses_are_rejected(string ip) =>
        Failures(o => o.Devices[0].IpAddress = ip).Should().ContainSingle(f => f.Contains("invalid IP"));

    [Fact]
    public void Missing_and_duplicate_devices_are_rejected()
    {
        Failures(o => o.Devices.Clear()).Should().ContainSingle(f => f.Contains("at least one device"));
        Failures(o => o.Devices[1].IpAddress = "192.168.1.1").Should().ContainSingle(f => f.Contains("more than once"));
    }

    [Fact]
    public void All_problems_are_reported_together() =>
        Failures(o => { o.IntervalSeconds = 0; o.TimeoutSeconds = 0; }).Should().HaveCount(2);
}
