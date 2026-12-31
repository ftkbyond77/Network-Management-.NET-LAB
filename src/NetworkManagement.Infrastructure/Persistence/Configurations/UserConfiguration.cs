using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NetworkManagement.Domain.Entities;

namespace NetworkManagement.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.Property(u => u.UserName).HasMaxLength(50);
        builder.Property(u => u.PasswordHash).HasMaxLength(200).IsUnicode(false);
        builder.HasIndex(u => u.UserName).IsUnique();
        builder.Property(u => u.TwoFactorSecret).HasMaxLength(500).IsUnicode(false);
    }
}

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.Property(a => a.UserName).HasMaxLength(50);
        builder.Property(a => a.Action).HasMaxLength(60);
        builder.Property(a => a.Detail).HasMaxLength(500);
        builder.Property(a => a.IpAddress).HasMaxLength(Lengths.IpAddress).IsUnicode(false);
        builder.HasIndex(a => a.TimeUtc);
    }
}
