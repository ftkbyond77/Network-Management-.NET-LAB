using FluentValidation;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Application.SecurityTesting;

/// <param name="LockedTests">Need proof of ownership first.</param>
/// <param name="Proof">What the owner has to publish. Null when nothing has to be proven.</param>
public record TargetView(
    int? Id, string Name, string Description, string Host, IReadOnlyList<int> Ports, TargetScope Scope,
    bool IsVerified, DateTime? VerifiedUtc, IReadOnlyList<SecurityTestType> AvailableTests,
    IReadOnlyList<SecurityTestType> LockedTests, OwnershipProof? Proof);

/// <summary>Either one is enough.</summary>
public record OwnershipProof(string DnsName, string DnsValue, string FileUrl, string FileContent);

/// <param name="HasPermission">The user states that they may test a private address.</param>
public record CreateTargetRequest(
    string Name, string Host, IReadOnlyList<int> Ports, string? HttpUrl, string? DownloadUrl, bool HasPermission);

public record VerifyTargetRequest(VerificationMethod Method);

/// <summary>A target with everything a test needs to know about it.</summary>
public record KnownTarget(TestTarget Target, int? Id, TargetScope Scope, DateTime? VerifiedUtc, string Token)
{
    /// <summary>Domains change hands, so a proof does not last forever.</summary>
    public static readonly TimeSpan ProofLifetime = TimeSpan.FromDays(90);

    public bool IsVerified => Scope switch
    {
        TargetScope.BuiltIn => true,
        TargetScope.Private => VerifiedUtc is not null,
        _ => VerifiedUtc > DateTime.UtcNow - ProofLifetime
    };
}

public class CreateTargetValidator : AbstractValidator<CreateTargetRequest>
{
    public CreateTargetValidator()
    {
        RuleFor(t => t.Name).NotEmpty().MaximumLength(100);
        RuleFor(t => t.Host).NotEmpty().MaximumLength(253)
            .Must(host => Uri.CheckHostName(host) != UriHostNameType.Unknown)
            .WithMessage("Enter only a host name or IP address, for example www.example.com.");
        RuleFor(t => t.Ports).NotNull().Must(ports => ports is null || ports.Count <= 50)
            .WithMessage("List up to 50 ports.");
        RuleForEach(t => t.Ports).InclusiveBetween(1, 65535);
        RuleFor(t => t.HttpUrl).Must(IsOnHost).WithMessage("The web address must start with http:// or https:// and use the same host.");
        RuleFor(t => t.DownloadUrl).Must(IsOnHost).WithMessage("The download address must start with http:// or https:// and use the same host.");
    }

    // An address on another host would get around the ownership check.
    private static bool IsOnHost(CreateTargetRequest target, string? url) =>
        string.IsNullOrEmpty(url) || (url.Length <= 500 && TestTarget.IsOnHost(url, target.Host));
}

public interface ISecurityTargetService
{
    Task<List<TargetView>> GetAllAsync(CancellationToken cancellationToken);
    Task<KnownTarget?> FindAsync(string name, CancellationToken cancellationToken);

    /// <param name="isAdmin">Only administrators may add private addresses.</param>
    Task<TargetView> CreateAsync(CreateTargetRequest request, string userName, bool isAdmin, CancellationToken cancellationToken);

    /// <summary>Looks for the proof now. Throws when it is not there.</summary>
    Task<TargetView> VerifyAsync(int id, VerificationMethod method, CancellationToken cancellationToken);
    Task<string> DeleteAsync(int id, CancellationToken cancellationToken);
}
