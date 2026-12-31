using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NetworkManagement.API.BackgroundServices;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Infrastructure.Persistence;

namespace NetworkManagement.IntegrationTests;

[Collection(ApiCollection.Name)]
public class DataMaintenanceTests(ApiFixture api)
{
    [Fact]
    public async Task Only_rows_older_than_the_retention_time_are_deleted()
    {
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        db.AuditLogs.AddRange(Entry("old", 366), Entry("recent", 364));
        await db.SaveChangesAsync();

        using var job = ActivatorUtilities.CreateInstance<DataMaintenance>(api.Services);
        await job.StartAsync(CancellationToken.None);
        for (var i = 0; i < 100 && await db.AuditLogs.AnyAsync(a => a.Action == "old"); i++)
            await Task.Delay(100);
        await job.StopAsync(CancellationToken.None);

        (await db.AuditLogs.Where(a => a.UserName == "retention").Select(a => a.Action).ToListAsync())
            .Should().Equal("recent");
    }

    private static AuditLog Entry(string action, int daysAgo) => new()
    {
        TimeUtc = DateTime.UtcNow.AddDays(-daysAgo),
        UserName = "retention",
        Action = action,
        Detail = "test",
        Success = true
    };
}
