using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Domain.Entities;

public class ApplicationUser
{
    public int Id { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public bool IsEnabled { get; set; } = true;
    public int FailedLogins { get; set; }
    public DateTime? LockedUntilUtc { get; set; }

    public bool TwoFactorEnabled { get; set; }

    /// <summary>Encrypted. Set before two-factor sign-in is on, while the user scans the code.</summary>
    public string? TwoFactorSecret { get; set; }

    /// <summary>Time step of the last accepted code, so that it cannot be used twice.</summary>
    public long LastTwoFactorStep { get; set; }

    /// <summary>Hashes of the codes for a lost phone. Each works once.</summary>
    public List<string> RecoveryCodes { get; set; } = [];

    /// <summary>Changes with the password or role, which ends existing sessions.</summary>
    public Guid SecurityStamp { get; set; } = Guid.NewGuid();
}
