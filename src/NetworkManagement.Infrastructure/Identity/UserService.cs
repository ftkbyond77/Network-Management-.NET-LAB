using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NetworkManagement.Application.Users;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Domain.Enums;
using NetworkManagement.Domain.Exceptions;
using NetworkManagement.Infrastructure.Persistence;

namespace NetworkManagement.Infrastructure.Identity;

public partial class UserService(PlatformDbContext db, IDataProtectionProvider protection) : IUserService
{
    private const int MaxFailedLogins = 5;
    private static readonly TimeSpan LockTime = TimeSpan.FromMinutes(15);

    // PBKDF2 with SHA-512. The count follows the OWASP recommendation: slow for
    // somebody who tries millions of passwords, unnoticeable for one sign-in.
    private static readonly PasswordHasher<ApplicationUser> Hasher =
        new(Options.Create(new PasswordHasherOptions { IterationCount = 210_000 }));

    // Checked when the name is unknown, so both cases take the same time and
    // an attacker cannot find out which names exist.
    private static readonly string DummyHash = Hasher.HashPassword(new(), Guid.NewGuid().ToString());

    public async Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.UserName == request.UserName, cancellationToken);
        var password = Hasher.VerifyHashedPassword(user ?? new(), user?.PasswordHash ?? DummyHash, request.Password);
        var isCorrect = password != PasswordVerificationResult.Failed;

        if (user is null || !user.IsEnabled || user.LockedUntilUtc > DateTime.UtcNow)
            return new LoginResult(null);

        if (isCorrect && user.TwoFactorEnabled)
        {
            if (string.IsNullOrWhiteSpace(request.Code))
                return new LoginResult(null, NeedsCode: true);

            // Wrong codes count like wrong passwords and lock the account too.
            isCorrect = UseSecondFactor(user, request.Code);
        }

        if (isCorrect)
        {
            // Older hashes with fewer rounds become stronger at the next sign-in.
            if (password == PasswordVerificationResult.SuccessRehashNeeded)
                user.PasswordHash = Hasher.HashPassword(user, request.Password);

            user.FailedLogins = 0;
            user.LockedUntilUtc = null;
        }
        else if (++user.FailedLogins >= MaxFailedLogins)
        {
            user.FailedLogins = 0;
            user.LockedUntilUtc = DateTime.UtcNow + LockTime;
        }

        await db.SaveChangesAsync(cancellationToken);
        return new LoginResult(isCorrect ? user : null);
    }

    public Task<bool> IsSessionValidAsync(int userId, Guid securityStamp, CancellationToken cancellationToken) =>
        db.Users.AnyAsync(u => u.Id == userId && u.IsEnabled && u.SecurityStamp == securityStamp, cancellationToken);

    public Task<List<UserInfo>> GetAllAsync(CancellationToken cancellationToken) =>
        db.Users.OrderBy(u => u.UserName)
            .Select(u => new UserInfo(u.Id, u.UserName, u.Role, u.IsEnabled, u.TwoFactorEnabled))
            .ToListAsync(cancellationToken);

    public async Task<UserInfo> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        if (await db.Users.AnyAsync(u => u.UserName == request.UserName, cancellationToken))
            throw new ConflictException($"The user name '{request.UserName}' is already taken.");

        var user = new ApplicationUser { UserName = request.UserName, Role = request.Role };
        user.PasswordHash = Hasher.HashPassword(user, request.Password);
        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);

        return ToInfo(user);
    }

    public async Task<UserInfo> UpdateAsync(int id, UpdateUserRequest request, CancellationToken cancellationToken)
    {
        var user = await FindAsync(id, cancellationToken);
        var losesAdmin = user is { Role: UserRole.Admin, IsEnabled: true }
            && (request.Role != UserRole.Admin || !request.IsEnabled);

        if (losesAdmin && !await db.Users.AnyAsync(
                u => u.Id != id && u.Role == UserRole.Admin && u.IsEnabled, cancellationToken))
            throw new ConflictException("This is the only active administrator. Create another one first.");

        user.Role = request.Role;
        user.IsEnabled = request.IsEnabled;
        user.SecurityStamp = Guid.NewGuid();
        await db.SaveChangesAsync(cancellationToken);

        return ToInfo(user);
    }

    public async Task<bool> ChangePasswordAsync(
        int id, ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var user = await FindAsync(id, cancellationToken);

        if (Hasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword)
            == PasswordVerificationResult.Failed)
            return false;

        user.PasswordHash = Hasher.HashPassword(user, request.NewPassword);
        user.SecurityStamp = Guid.NewGuid();
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> EnsureInitialAdminAsync(
        string userName, string password, CancellationToken cancellationToken)
    {
        if (await db.Users.AnyAsync(cancellationToken))
            return false;

        await CreateAsync(new CreateUserRequest(userName, password, UserRole.Admin), cancellationToken);
        return true;
    }

    private async Task<ApplicationUser> FindAsync(int id, CancellationToken cancellationToken) =>
        await db.Users.FindAsync([id], cancellationToken) ?? throw new NotFoundException("User not found.");

    private static UserInfo ToInfo(ApplicationUser user) => new(user.Id, user.UserName, user.Role, user.IsEnabled, user.TwoFactorEnabled);
}
