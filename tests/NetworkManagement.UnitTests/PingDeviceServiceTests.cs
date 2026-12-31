using System.Diagnostics;
using Microsoft.Extensions.Options;
using NetworkManagement.Application.Configuration;
using NetworkManagement.Domain.Enums;
using NetworkManagement.Infrastructure.Monitoring;

namespace NetworkManagement.UnitTests;

/// <summary>These send real ICMP packets, so they need a working network stack.</summary>
[Trait("Category", "Network")]
public class PingDeviceServiceTests
{
    // Reserved for documentation (RFC 5737), so no real device should answer.
    private const string UnusedAddress = "192.0.2.1";

    private static PingDeviceService Create(int timeoutSeconds) =>
        new(Options.Create(new NetworkMonitoringOptions { TimeoutSeconds = timeoutSeconds }));

    [Fact]
    public async Task This_computer_is_online()
    {
        var result = await Create(3).CheckDeviceAsync("127.0.0.1", CancellationToken.None);

        result.Status.Should().Be(DeviceStatus.Online);
        result.RoundTripTime.Should().NotBeNull();
    }

    [Fact]
    public async Task An_address_that_never_answers_is_offline()
    {
        var result = await Create(1).CheckDeviceAsync(UnusedAddress, CancellationToken.None);

        result.Status.Should().Be(DeviceStatus.Offline);
        result.RoundTripTime.Should().BeNull();
    }

    [Fact]
    public async Task Cancelling_does_not_wait_for_the_timeout()
    {
        using var cancellation = new CancellationTokenSource(100);
        var clock = Stopwatch.StartNew();

        var check = () => Create(30).CheckDeviceAsync(UnusedAddress, cancellation.Token);

        await check.Should().ThrowAsync<OperationCanceledException>();
        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(10));
    }
}
