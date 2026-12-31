using Microsoft.EntityFrameworkCore;
using NetworkManagement.Application.Models;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Domain.Enums;
using NetworkManagement.Infrastructure.Persistence.Repositories;

namespace NetworkManagement.IntegrationTests;

[Collection(DatabaseCollection.Name)]
public class SqlDeviceRepositoryTests(DatabaseFixture database)
{
    private static readonly CancellationToken None = CancellationToken.None;

    [Fact]
    public async Task The_model_matches_the_migrations()
    {
        await using var db = database.CreateContext();

        db.Database.HasPendingModelChanges().Should().BeFalse();
        (await db.Database.GetPendingMigrationsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Check_results_update_the_device_and_its_history()
    {
        var time = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        await using (var db = database.CreateContext())
        {
            var repository = new SqlDeviceRepository(db);
            await repository.AddAsync(new NetworkDevice { IpAddress = "10.1.0.1", Name = "เราเตอร์" }, None);
            await repository.SaveCheckResultsAsync(
                [
                    new("10.1.0.1", DeviceStatus.Online, TimeSpan.FromMilliseconds(12)),
                    new("10.1.0.99", DeviceStatus.Online)
                ], time, None);
        }

        // A second context proves the values came from SQL Server.
        await using var fresh = database.CreateContext();
        var reader = new SqlDeviceRepository(fresh);
        var device = await reader.GetByIpAddressAsync("10.1.0.1", None);

        device!.Name.Should().Be("เราเตอร์");
        device.Status.Should().Be(DeviceStatus.Online);
        device.LastRoundTripMs.Should().Be(12);
        device.LastCheckedUtc.Should().Be(time);
        device.LastCheckedUtc!.Value.Kind.Should().Be(DateTimeKind.Utc);
        (await reader.GetHistoryAsync(device.Id, time.AddMinutes(-1), None)).Should().ContainSingle();
        (await reader.GetHistoryAsync(device.Id, time.AddMinutes(1), None)).Should().BeEmpty();
    }

    [Fact]
    public async Task The_same_address_cannot_be_added_twice()
    {
        await using var db = database.CreateContext();
        var repository = new SqlDeviceRepository(db);
        await repository.AddAsync(new NetworkDevice { IpAddress = "10.1.0.2" }, None);

        var addAgain = () => repository.AddAsync(new NetworkDevice { IpAddress = "10.1.0.2" }, None);

        await addAgain.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Deleting_a_device_removes_its_history()
    {
        await using var db = database.CreateContext();
        var repository = new SqlDeviceRepository(db);
        var device = new NetworkDevice { IpAddress = "10.1.0.3" };
        await repository.AddAsync(device, None);
        await repository.SaveCheckResultsAsync([new("10.1.0.3", DeviceStatus.Offline)], DateTime.UtcNow, None);

        (await repository.DeleteAsync(device.Id, None)).Should().BeTrue();
        (await repository.DeleteAsync(device.Id, None)).Should().BeFalse();
        (await db.DeviceChecks.CountAsync(c => c.DeviceId == device.Id)).Should().Be(0);
    }
}
