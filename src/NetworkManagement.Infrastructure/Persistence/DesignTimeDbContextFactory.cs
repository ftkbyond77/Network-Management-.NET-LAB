using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace NetworkManagement.Infrastructure.Persistence;

/// <summary>Used only by the "dotnet ef" command. The app reads its own configuration.</summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<PlatformDbContext>
{
    public PlatformDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Platform")
            ?? @"Server=.\SQLSERVER2022;Database=NetworkManagement;Integrated Security=true;TrustServerCertificate=true";

        return new PlatformDbContext(
            new DbContextOptionsBuilder<PlatformDbContext>().UseSqlServer(connection).Options);
    }
}
