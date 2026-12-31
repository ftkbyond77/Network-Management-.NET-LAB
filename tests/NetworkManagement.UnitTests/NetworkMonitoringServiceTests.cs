using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NetworkManagement.Application.Configuration;
using NetworkManagement.Application.Interfaces;
using NetworkManagement.Application.Models;
using NetworkManagement.Application.Services;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Domain.Enums;
using NetworkManagement.Infrastructure.Persistence.Repositories;

namespace NetworkManagement.UnitTests;

public class NetworkMonitoringServiceTests
{
    [Fact]
    public void Traffic_summary_matches_the_v3_baseline()
    {
        var service = Create(new FakeDeviceService(), deviceCount: 1);

        var summary = service.AnalyzeTraffic(SamplePackets.V3());

        summary.TotalPackets.Should().Be(10);
        summary.UniqueIPs.Should().Be(5);
        summary.TotalTrafficKB.Should().BeApproximately(1297, 0.0001);
        summary.AveragePacketKB.Should().BeApproximately(129.7, 0.0001);
    }

    [Fact]
    public async Task A_failed_check_is_reported_without_stopping_the_others()
    {
        var checks = new FakeDeviceService
        {
            Check = (ip, _) => ip == "10.0.0.2"
                ? throw new InvalidOperationException("broken")
                : Task.FromResult(DeviceStatus.Online)
        };
        var repository = Devices(3);

        var results = await Create(checks, repository).MonitorDevicesAsync(CancellationToken.None);

        DeviceStatus[] expected = [DeviceStatus.Online, DeviceStatus.Error, DeviceStatus.Online];
        results.Select(r => r.Status).Should().Equal(expected);
        results.Select(r => r.IpAddress).Should().Equal("10.0.0.1", "10.0.0.2", "10.0.0.3");

        var stored = await repository.GetAllAsync(CancellationToken.None);
        stored.Select(d => d.Status).Should().Equal(expected);
    }

    [Fact]
    public async Task No_more_than_the_configured_number_run_at_once()
    {
        int running = 0, highest = 0;
        var checks = new FakeDeviceService
        {
            Check = async (_, token) =>
            {
                var now = Interlocked.Increment(ref running);
                InterlockedMax(ref highest, now);
                await Task.Delay(30, token);
                Interlocked.Decrement(ref running);
                return DeviceStatus.Online;
            }
        };

        var results = await Create(checks, Devices(9), maxConcurrent: 3)
            .MonitorDevicesAsync(CancellationToken.None);

        results.Should().HaveCount(9);
        highest.Should().Be(3);
    }

    [Fact]
    public async Task Cancelling_stops_running_and_waiting_checks()
    {
        using var cancellation = new CancellationTokenSource();
        var checks = new FakeDeviceService
        {
            Check = async (_, token) =>
            {
                await Task.Delay(Timeout.Infinite, token);
                return DeviceStatus.Online;
            }
        };

        var run = Create(checks, Devices(5), maxConcurrent: 1).MonitorDevicesAsync(cancellation.Token);
        cancellation.Cancel();

        var wait = async () => await run.WaitAsync(TimeSpan.FromSeconds(5));
        await wait.Should().ThrowAsync<OperationCanceledException>();
    }

    private static NetworkMonitoringService Create(FakeDeviceService checks, int deviceCount) =>
        Create(checks, Devices(deviceCount));

    private static NetworkMonitoringService Create(
        FakeDeviceService checks, IDeviceRepository repository, int maxConcurrent = 10) =>
        new(
            new PacketAnalyzer(),
            checks,
            repository,
            Options.Create(new NetworkMonitoringOptions { MaxConcurrentDevices = maxConcurrent }),
            NullLogger<NetworkMonitoringService>.Instance);

    private static InMemoryDeviceRepository Devices(int count) =>
        new(Enumerable.Range(1, count).Select(i => new NetworkDevice { IpAddress = $"10.0.0.{i}" }));

    private static void InterlockedMax(ref int target, int value)
    {
        int current;
        while (value > (current = Volatile.Read(ref target))
               && Interlocked.CompareExchange(ref target, value, current) != current) { }
    }

    private sealed class FakeDeviceService : INetworkDeviceService
    {
        public Func<string, CancellationToken, Task<DeviceStatus>> Check { get; init; } =
            (_, _) => Task.FromResult(DeviceStatus.Online);

        public async Task<DeviceCheckResult> CheckDeviceAsync(string ipAddress, CancellationToken cancellationToken) =>
            new(ipAddress, await Check(ipAddress, cancellationToken));
    }
}
