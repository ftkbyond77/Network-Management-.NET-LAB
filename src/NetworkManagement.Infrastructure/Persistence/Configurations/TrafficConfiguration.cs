using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NetworkManagement.Domain.Entities;

namespace NetworkManagement.Infrastructure.Persistence.Configurations;

internal static class Lengths
{
    public const int IpAddress = 45;
    public const int InterfaceName = 200;
    public const int Process = 60;
    public const int HostName = 255;
}

internal sealed class CollectorConfiguration : IEntityTypeConfiguration<Collector>
{
    public void Configure(EntityTypeBuilder<Collector> builder)
    {
        builder.Property(c => c.Name).HasMaxLength(100);
        builder.HasIndex(c => c.Name).IsUnique();
        builder.Property(c => c.MachineName).HasMaxLength(100);
        builder.Property(c => c.RunningInterface).HasMaxLength(Lengths.InterfaceName);
        builder.Property(c => c.WantedInterface).HasMaxLength(Lengths.InterfaceName);
        builder.Property(c => c.LastError).HasMaxLength(500);
        builder.Property(c => c.Filter).HasMaxLength(200);
        builder.HasMany(c => c.Interfaces).WithOne().HasForeignKey(i => i.CollectorId);
    }
}

internal sealed class CollectorInterfaceConfiguration : IEntityTypeConfiguration<CollectorInterface>
{
    public void Configure(EntityTypeBuilder<CollectorInterface> builder)
    {
        builder.Property(i => i.Name).HasMaxLength(Lengths.InterfaceName);
        builder.Property(i => i.Description).HasMaxLength(300);
        builder.Property(i => i.Addresses).HasMaxLength(1000);
    }
}

internal sealed class TrafficSnapshotConfiguration : IEntityTypeConfiguration<TrafficSnapshot>
{
    public void Configure(EntityTypeBuilder<TrafficSnapshot> builder)
    {
        builder.Property(s => s.InterfaceName).HasMaxLength(Lengths.InterfaceName);
        builder.HasIndex(s => s.BatchId).IsUnique();
        builder.HasIndex(s => s.TimeUtc);
        builder.HasOne<Collector>().WithMany().HasForeignKey(s => s.CollectorId);
    }
}

internal sealed class NetworkFlowConfiguration : IEntityTypeConfiguration<NetworkFlow>
{
    public void Configure(EntityTypeBuilder<NetworkFlow> builder)
    {
        builder.Property(f => f.InterfaceName).HasMaxLength(Lengths.InterfaceName);
        builder.Property(f => f.SourceIp).HasMaxLength(Lengths.IpAddress).IsUnicode(false);
        builder.Property(f => f.DestinationIp).HasMaxLength(Lengths.IpAddress).IsUnicode(false);
        builder.Property(f => f.Process).HasMaxLength(Lengths.Process);
        builder.HasOne<Collector>().WithMany().HasForeignKey(f => f.CollectorId);

        // Reports filter by time and add up bytes. With these columns in the
        // index SQL Server does not have to read the table itself.
        builder.HasIndex(f => f.TimeUtc).IncludeProperties(f => new
        {
            f.SourceIp,
            f.DestinationIp,
            f.SourcePort,
            f.DestinationPort,
            f.Protocol,
            f.Packets,
            f.Bytes,
            f.IsOutbound,
            f.SynCount,
            f.Process
        });
    }
}

internal sealed class DnsQueryCountConfiguration : IEntityTypeConfiguration<DnsQueryCount>
{
    public void Configure(EntityTypeBuilder<DnsQueryCount> builder)
    {
        builder.Property(d => d.Name).HasMaxLength(255).IsUnicode(false);
        builder.HasIndex(d => d.TimeUtc).IncludeProperties(d => new { d.Name, d.Count });
        builder.HasOne<Collector>().WithMany().HasForeignKey(d => d.CollectorId);
    }
}

internal sealed class ConnectionRecordConfiguration : IEntityTypeConfiguration<ConnectionRecord>
{
    public void Configure(EntityTypeBuilder<ConnectionRecord> builder)
    {
        builder.Property(c => c.Key).HasMaxLength(120).IsUnicode(false);
        builder.Property(c => c.ClientIp).HasMaxLength(Lengths.IpAddress).IsUnicode(false);
        builder.Property(c => c.ServerIp).HasMaxLength(Lengths.IpAddress).IsUnicode(false);
        builder.Property(c => c.Process).HasMaxLength(Lengths.Process);
        builder.Property(c => c.ServerName).HasMaxLength(Lengths.HostName).IsUnicode(false);
        builder.HasOne<Collector>().WithMany().HasForeignKey(c => c.CollectorId);
        builder.HasIndex(c => new { c.CollectorId, c.Key });
        builder.HasIndex(c => new { c.State, c.LastSeenUtc });
        builder.HasIndex(c => c.FirstSeenUtc);
        builder.HasIndex(c => c.LastSeenUtc);
    }
}
