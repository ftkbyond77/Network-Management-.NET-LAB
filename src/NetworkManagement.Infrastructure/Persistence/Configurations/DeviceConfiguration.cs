using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NetworkManagement.Domain.Entities;

namespace NetworkManagement.Infrastructure.Persistence.Configurations;

internal sealed class DeviceConfiguration : IEntityTypeConfiguration<NetworkDevice>
{
    public void Configure(EntityTypeBuilder<NetworkDevice> builder)
    {
        // 45 characters is the longest text form of an IPv6 address.
        builder.Property(d => d.IpAddress).HasMaxLength(45).IsUnicode(false);
        builder.Property(d => d.Name).HasMaxLength(100);
        builder.Property(d => d.DeviceType).HasMaxLength(50);
        builder.HasIndex(d => d.IpAddress).IsUnique();
    }
}

internal sealed class DeviceCheckConfiguration : IEntityTypeConfiguration<DeviceCheck>
{
    public void Configure(EntityTypeBuilder<DeviceCheck> builder)
    {
        builder.HasOne<NetworkDevice>().WithMany()
            .HasForeignKey(c => c.DeviceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(c => new { c.DeviceId, c.TimeUtc });
        builder.HasIndex(c => c.TimeUtc);
    }
}
