using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NetworkManagement.Infrastructure.Persistence;

namespace NetworkManagement.IntegrationTests;

/// <summary>
/// Creates a new SQL Server database from the real migrations and drops it at
/// the end. Set TEST_SQL_CONNECTION to use another server, for example in CI.
/// </summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    public string ConnectionString { get; } = new SqlConnectionStringBuilder(
        Environment.GetEnvironmentVariable("TEST_SQL_CONNECTION")
        ?? @"Server=.\SQLSERVER2022;Integrated Security=true;TrustServerCertificate=true")
    {
        InitialCatalog = $"NetworkManagement_Test_{Guid.NewGuid():N}"
    }.ConnectionString;

    public PlatformDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<PlatformDbContext>().UseSqlServer(ConnectionString).Options);

    public async Task InitializeAsync()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await using var db = CreateContext();
        await db.Database.EnsureDeletedAsync();
    }
}

[CollectionDefinition(Name)]
public class DatabaseCollection : ICollectionFixture<DatabaseFixture>
{
    public const string Name = "Database";
}
