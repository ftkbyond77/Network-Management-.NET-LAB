using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Domain.Entities;

/// <summary>A computer or website that people added for security tests.</summary>
public class SecurityTarget
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Host { get; set; } = string.Empty;
    public List<int> Ports { get; set; } = [];
    public string? HttpUrl { get; set; }
    public string? DownloadUrl { get; set; }
    public TargetScope Scope { get; set; }

    /// <summary>The owner publishes this value to prove control over the host. It is not a secret.</summary>
    public string VerificationToken { get; set; } = string.Empty;

    /// <summary>Null until permission is proven or confirmed.</summary>
    public DateTime? VerifiedUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedUtc { get; set; }
}
