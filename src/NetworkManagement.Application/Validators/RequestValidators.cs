using FluentValidation;
using NetworkManagement.Application.Collectors;
using NetworkManagement.Application.Contracts;
using NetworkManagement.Application.Users;

namespace NetworkManagement.Application.Validators;

public record CreateDeviceRequest(string IpAddress, string Name, string DeviceType);

public class CreateDeviceValidator : AbstractValidator<CreateDeviceRequest>
{
    public CreateDeviceValidator()
    {
        RuleFor(d => d.IpAddress).Must(IpAddressText.IsValid).WithMessage("Enter a full IP address, for example 192.168.1.1.");
        RuleFor(d => d.Name).NotEmpty().MaximumLength(100);
        RuleFor(d => d.DeviceType).NotEmpty().MaximumLength(50);
    }
}

public class CreateUserValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserValidator()
    {
        RuleFor(u => u.UserName).NotEmpty().MaximumLength(50).Matches("^[A-Za-z0-9._-]+$")
            .WithMessage("Use only letters, numbers, dots, dashes and underscores.");
        RuleFor(u => u.Password).StrongPassword();
        RuleFor(u => u.Role).IsInEnum();
    }
}

public class ChangePasswordValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordValidator()
    {
        RuleFor(p => p.CurrentPassword).NotEmpty();
        RuleFor(p => p.NewPassword).StrongPassword();
    }
}

public class StartCollectorValidator : AbstractValidator<StartCollectorRequest>
{
    public StartCollectorValidator()
    {
        RuleFor(s => s.InterfaceName).NotEmpty().MaximumLength(200);
        RuleFor(s => s.Filter).MaximumLength(200);
    }
}

public class HeartbeatValidator : AbstractValidator<CollectorHeartbeat>
{
    public HeartbeatValidator()
    {
        RuleFor(h => h.Name).NotEmpty().MaximumLength(100);
        RuleFor(h => h.MachineName).NotEmpty().MaximumLength(100);
        RuleFor(h => h.Interfaces).NotNull().Must(i => i is null || i.Count <= 200);
        RuleForEach(h => h.Interfaces).ChildRules(i =>
        {
            i.RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
            i.RuleFor(x => x.Addresses).NotNull();
        });
        RuleFor(h => h.Sockets).NotNull().Must(s => s is null || s.Count <= 1000);
    }
}

public class TrafficBatchValidator : AbstractValidator<TrafficBatch>
{
    public TrafficBatchValidator()
    {
        RuleFor(b => b.BatchId).NotEmpty();
        RuleFor(b => b.CollectorName).NotEmpty().MaximumLength(100);
        RuleFor(b => b.InterfaceName).NotEmpty().MaximumLength(200);
        RuleFor(b => b.WindowStartUtc)
            .Must(t => t > DateTime.UtcNow.AddDays(-2) && t < DateTime.UtcNow.AddMinutes(5))
            .WithMessage("The window start is not a recent UTC time. Check the collector's clock.");
        RuleFor(b => b.DurationMs).GreaterThan(0).LessThanOrEqualTo(600_000);
        RuleFor(b => new { b.BytesIn, b.BytesOut, b.PacketsIn, b.PacketsOut, b.PacketsDropped })
            .Must(b => b is { BytesIn: >= 0, BytesOut: >= 0, PacketsIn: >= 0, PacketsOut: >= 0, PacketsDropped: >= 0 })
            .WithMessage("Totals cannot be negative.").WithName("Totals");
        RuleFor(b => b.Protocols).Must(p => p.Select(x => x.Protocol).Distinct().Count() == p.Count)
            .WithMessage("Each protocol may appear once.");
        RuleFor(b => b.Flows).Must(f => f.Count <= 5000).WithMessage("A batch may hold 5000 flows.");
        RuleForEach(b => b.Flows).ChildRules(f =>
        {
            f.RuleFor(x => x.SourceIp).Must(IpAddressText.IsValid);
            f.RuleFor(x => x.DestinationIp).Must(IpAddressText.IsValid);
            f.RuleFor(x => x.SourcePort).InclusiveBetween(0, 65535);
            f.RuleFor(x => x.DestinationPort).InclusiveBetween(0, 65535);
            f.RuleFor(x => x.Bytes).GreaterThanOrEqualTo(0);
            f.RuleFor(x => x.Packets).GreaterThanOrEqualTo(0);
            f.RuleFor(x => x.Process).MaximumLength(60);
            f.RuleFor(x => x.RemoteName).MaximumLength(255);
        });
        RuleFor(b => b.DnsQueries).Must(d => d.Count <= 1000);
        RuleForEach(b => b.DnsQueries).ChildRules(d => d.RuleFor(x => x.Name).NotEmpty().MaximumLength(255));
    }
}

public class LiveSampleValidator : AbstractValidator<LiveSample>
{
    public LiveSampleValidator()
    {
        RuleFor(s => s.CollectorName).NotEmpty().MaximumLength(100);
        RuleFor(s => s.InterfaceName).NotEmpty().MaximumLength(200);
        RuleFor(s => s.DurationMs).GreaterThan(0).LessThanOrEqualTo(60_000);
        RuleFor(s => new { s.BytesIn, s.BytesOut, s.Packets }).Must(s => s is { BytesIn: >= 0, BytesOut: >= 0, Packets: >= 0 })
            .WithMessage("Totals cannot be negative.").WithName("Totals");
        RuleFor(s => s.TopFlows).Must(f => f.Count <= 50);
        RuleFor(s => s.LastPackets).Must(p => p.Count <= 50);
        RuleForEach(s => s.TopFlows).ChildRules(f =>
        {
            f.RuleFor(x => x.SourceIp).Must(IpAddressText.IsValid);
            f.RuleFor(x => x.DestinationIp).Must(IpAddressText.IsValid);
            f.RuleFor(x => x.Process).MaximumLength(60);
            f.RuleFor(x => x.RemoteName).MaximumLength(255);
        });
        RuleForEach(s => s.LastPackets).ChildRules(p =>
        {
            p.RuleFor(x => x.SourceIp).Must(IpAddressText.IsValid);
            p.RuleFor(x => x.DestinationIp).Must(IpAddressText.IsValid);
            p.RuleFor(x => x.Info).MaximumLength(300);
        });
    }
}

internal static class PasswordRules
{
    // Length matters more than special characters (NIST SP 800-63B).
    public static IRuleBuilderOptions<T, string> StrongPassword<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MinimumLength(12).MaximumLength(128);
}
