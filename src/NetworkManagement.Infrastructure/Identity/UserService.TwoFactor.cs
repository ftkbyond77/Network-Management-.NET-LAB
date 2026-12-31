using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using NetworkManagement.Application.Users;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Domain.Exceptions;

namespace NetworkManagement.Infrastructure.Identity;

/// <summary>Sign-in with a second factor: a code from an authenticator app, or a recovery code.</summary>
public partial class UserService
{
    private const string Issuer = "Network Management";
    private const int RecoveryCodeCount = 8;

    // The secret itself is stored encrypted; a hash would not do, because the
    // server has to calculate the codes from it.
    private readonly IDataProtector _protector = protection.CreateProtector("TwoFactorSecret");

    public async Task<TwoFactorStatus> GetTwoFactorAsync(int id, CancellationToken cancellationToken)
    {
        var user = await FindAsync(id, cancellationToken);
        return new TwoFactorStatus(user.TwoFactorEnabled, user.RecoveryCodes.Count);
    }

    public async Task<TwoFactorSetup> SetUpTwoFactorAsync(int id, CancellationToken cancellationToken)
    {
        var user = await FindAsync(id, cancellationToken);
        if (user.TwoFactorEnabled)
            throw new ConflictException("Two-factor sign-in is already on.");

        var secret = OneTimePassword.CreateSecret();
        user.TwoFactorSecret = _protector.Protect(Convert.ToBase64String(secret));
        await db.SaveChangesAsync(cancellationToken);

        var text = OneTimePassword.ToBase32(secret);
        return new TwoFactorSetup(text,
            $"otpauth://totp/{Uri.EscapeDataString($"{Issuer}:{user.UserName}")}?secret={text}&issuer={Uri.EscapeDataString(Issuer)}");
    }

    public async Task<IReadOnlyList<string>?> EnableTwoFactorAsync(int id, string code, CancellationToken cancellationToken)
    {
        var user = await FindAsync(id, cancellationToken);
        if (user.TwoFactorEnabled || user.TwoFactorSecret is null)
            throw new ConflictException("Start the setup of two-factor sign-in again.");
        if (!UseAppCode(user, code))
            return null;

        var codes = Enumerable.Range(0, RecoveryCodeCount)
            .Select(_ => OneTimePassword.ToBase32(RandomNumberGenerator.GetBytes(10)).ToLowerInvariant()).ToList();
        user.TwoFactorEnabled = true;
        user.RecoveryCodes = codes.Select(HashRecoveryCode).ToList();
        await db.SaveChangesAsync(cancellationToken);
        return codes;
    }

    public async Task<bool> DisableTwoFactorAsync(int id, string password, CancellationToken cancellationToken)
    {
        var user = await FindAsync(id, cancellationToken);
        if (Hasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed)
            return false;

        ClearTwoFactor(user);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<UserInfo> ResetTwoFactorAsync(int id, CancellationToken cancellationToken)
    {
        var user = await FindAsync(id, cancellationToken);
        ClearTwoFactor(user);
        await db.SaveChangesAsync(cancellationToken);
        return ToInfo(user);
    }

    private bool UseSecondFactor(ApplicationUser user, string code)
    {
        code = code.Replace(" ", "").ToLowerInvariant();
        return UseAppCode(user, code) || UseRecoveryCode(user, code);
    }

    private bool UseAppCode(ApplicationUser user, string code)
    {
        byte[] secret;
        try
        {
            secret = Convert.FromBase64String(_protector.Unprotect(user.TwoFactorSecret!));
        }
        catch (CryptographicException)
        {
            // The encryption key of the server was replaced. A recovery code still works.
            return false;
        }

        if (OneTimePassword.Verify(secret, code.Trim(), DateTime.UtcNow, user.LastTwoFactorStep) is not { } step)
            return false;

        user.LastTwoFactorStep = step;
        return true;
    }

    private static bool UseRecoveryCode(ApplicationUser user, string code)
    {
        var hash = HashRecoveryCode(code);
        if (!user.RecoveryCodes.Contains(hash)) return false;

        user.RecoveryCodes = user.RecoveryCodes.Where(c => c != hash).ToList();
        return true;
    }

    // A fast hash is enough: 80 random bits cannot be guessed, unlike a password.
    private static string HashRecoveryCode(string code) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(code)));

    private static void ClearTwoFactor(ApplicationUser user)
    {
        user.TwoFactorEnabled = false;
        user.TwoFactorSecret = null;
        user.LastTwoFactorStep = 0;
        user.RecoveryCodes = [];
        user.SecurityStamp = Guid.NewGuid();
    }
}
