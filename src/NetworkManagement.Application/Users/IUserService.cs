using NetworkManagement.Domain.Entities;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Application.Users;

public record UserInfo(int Id, string UserName, UserRole Role, bool IsEnabled, bool TwoFactorEnabled);

/// <param name="Code">Only for users with two-factor sign-in: from the app, or a recovery code.</param>
public record LoginRequest(string UserName, string Password, string? Code = null);

/// <param name="User">Null when the sign-in was refused.</param>
/// <param name="NeedsCode">The password was right, but the code is missing.</param>
public record LoginResult(ApplicationUser? User, bool NeedsCode = false);

public record TwoFactorStatus(bool IsEnabled, int RecoveryCodesLeft);

/// <param name="Uri">For the QR code that an authenticator app reads.</param>
public record TwoFactorSetup(string Secret, string Uri);

public record TwoFactorCodeRequest(string Code);

public record PasswordRequest(string Password);

public record CreateUserRequest(string UserName, string Password, UserRole Role);

public record UpdateUserRequest(UserRole Role, bool IsEnabled);

public record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public interface IUserService
{
    /// <summary>Refuses a wrong name, password or code, and a locked or disabled account.</summary>
    Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    Task<bool> IsSessionValidAsync(int userId, Guid securityStamp, CancellationToken cancellationToken);

    Task<List<UserInfo>> GetAllAsync(CancellationToken cancellationToken);
    Task<UserInfo> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken);
    Task<UserInfo> UpdateAsync(int id, UpdateUserRequest request, CancellationToken cancellationToken);
    Task<bool> ChangePasswordAsync(int id, ChangePasswordRequest request, CancellationToken cancellationToken);

    Task<TwoFactorStatus> GetTwoFactorAsync(int id, CancellationToken cancellationToken);
    Task<TwoFactorSetup> SetUpTwoFactorAsync(int id, CancellationToken cancellationToken);

    /// <returns>The recovery codes, or null when the code is wrong.</returns>
    Task<IReadOnlyList<string>?> EnableTwoFactorAsync(int id, string code, CancellationToken cancellationToken);
    Task<bool> DisableTwoFactorAsync(int id, string password, CancellationToken cancellationToken);

    /// <summary>For an administrator, when a user lost the phone and the recovery codes.</summary>
    Task<UserInfo> ResetTwoFactorAsync(int id, CancellationToken cancellationToken);

    /// <summary>Creates the first administrator when there are no users yet.</summary>
    Task<bool> EnsureInitialAdminAsync(string userName, string password, CancellationToken cancellationToken);
}
