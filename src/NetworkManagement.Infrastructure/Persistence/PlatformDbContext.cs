using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using NetworkManagement.Domain.Entities;

namespace NetworkManagement.Infrastructure.Persistence;

public class PlatformDbContext(DbContextOptions<PlatformDbContext> options) : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<NetworkDevice> Devices => Set<NetworkDevice>();
    public DbSet<DeviceCheck> DeviceChecks => Set<DeviceCheck>();
    public DbSet<Collector> Collectors => Set<Collector>();
    public DbSet<TrafficSnapshot> TrafficSnapshots => Set<TrafficSnapshot>();
    public DbSet<NetworkFlow> Flows => Set<NetworkFlow>();
    public DbSet<DnsQueryCount> DnsQueries => Set<DnsQueryCount>();
    public DbSet<ConnectionRecord> Connections => Set<ConnectionRecord>();
    public DbSet<AnomalyEvent> Anomalies => Set<AnomalyEvent>();
    public DbSet<SecurityTest> SecurityTests => Set<SecurityTest>();
    public DbSet<SecurityTarget> SecurityTargets => Set<SecurityTarget>();
    public DbSet<ApplicationUser> Users => Set<ApplicationUser>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    /// <summary>Keys that protect the login cookie, so logins survive a restart.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PlatformDbContext).Assembly);

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        builder.Properties<DateTime>().HaveConversion<UtcConverter>().HavePrecision(3);
        builder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(30).AreUnicode(false);
    }

    // SQL Server does not store the time zone, so values come back marked as
    // UTC. Without this the JSON has no "Z" and browsers read it as local time.
    private sealed class UtcConverter() : ValueConverter<DateTime, DateTime>(
        value => value,
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
