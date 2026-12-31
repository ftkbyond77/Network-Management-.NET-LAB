using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NetworkManagement.Domain.Entities;

namespace NetworkManagement.Infrastructure.Persistence.Configurations;

internal sealed class AnomalyConfiguration : IEntityTypeConfiguration<AnomalyEvent>
{
    public void Configure(EntityTypeBuilder<AnomalyEvent> builder)
    {
        builder.Property(a => a.SourceIp).HasMaxLength(Lengths.IpAddress).IsUnicode(false);
        builder.Property(a => a.TargetIp).HasMaxLength(Lengths.IpAddress).IsUnicode(false);
        builder.Property(a => a.Explanation).HasMaxLength(500);
        builder.Property(a => a.Metric).HasMaxLength(50);
        builder.Property(a => a.AcknowledgedBy).HasMaxLength(50);
        builder.HasOne<Collector>().WithMany().HasForeignKey(a => a.CollectorId);
        builder.HasIndex(a => a.TimeUtc);
    }
}

internal sealed class SecurityTestConfiguration : IEntityTypeConfiguration<SecurityTest>
{
    public void Configure(EntityTypeBuilder<SecurityTest> builder)
    {
        builder.Property(t => t.TargetName).HasMaxLength(100);
        builder.Property(t => t.TargetAddress).HasMaxLength(Lengths.IpAddress).IsUnicode(false);
        builder.Property(t => t.RequestedBy).HasMaxLength(50);
        builder.Property(t => t.Summary).HasMaxLength(500);
        builder.HasMany(t => t.Results).WithOne().HasForeignKey(r => r.SecurityTestId);
    }
}

internal sealed class SecurityTestResultConfiguration : IEntityTypeConfiguration<SecurityTestResult>
{
    public void Configure(EntityTypeBuilder<SecurityTestResult> builder)
    {
        builder.Property(r => r.Step).HasMaxLength(100);
        builder.Property(r => r.Detail).HasMaxLength(500);
        builder.Property(r => r.Advice).HasMaxLength(500);
    }
}

internal sealed class SecurityTargetConfiguration : IEntityTypeConfiguration<SecurityTarget>
{
    public void Configure(EntityTypeBuilder<SecurityTarget> builder)
    {
        builder.Property(t => t.Name).HasMaxLength(100);
        builder.HasIndex(t => t.Name).IsUnique();
        builder.Property(t => t.Host).HasMaxLength(253);
        builder.Property(t => t.HttpUrl).HasMaxLength(500);
        builder.Property(t => t.DownloadUrl).HasMaxLength(500);
        builder.Property(t => t.VerificationToken).HasMaxLength(50).IsUnicode(false);
        builder.Property(t => t.CreatedBy).HasMaxLength(50);
    }
}
