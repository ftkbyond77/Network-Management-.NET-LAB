using Microsoft.Extensions.Options;

namespace NetworkManagement.API.Extensions;

public class PlatformAuthenticationOptions
{
    public const string SectionName = "Authentication";

    public string InitialAdminUser { get; set; } = "admin";

    /// <summary>Used once, when the database has no users.</summary>
    public string InitialAdminPassword { get; set; } = string.Empty;
    public int SessionHours { get; set; } = 8;
    public string CollectorApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Encrypts the keys that the API stores in the database. When it changes,
    /// everybody signs in again and two-factor apps have to be set up again.
    /// </summary>
    public string DataEncryptionKey { get; set; } = string.Empty;
}

public class AuthenticationOptionsValidator : IValidateOptions<PlatformAuthenticationOptions>
{
    public ValidateOptionsResult Validate(string? name, PlatformAuthenticationOptions options)
    {
        var errors = new List<string>();

        if (options.CollectorApiKey.Length < 32)
            errors.Add("Authentication:CollectorApiKey must be at least 32 characters. Run deploy/scripts/new-env.ps1 to create one.");
        if (options.DataEncryptionKey.Length < 32)
            errors.Add("Authentication:DataEncryptionKey must be at least 32 characters. Run deploy/scripts/new-env.ps1 to create one.");
        if (options.InitialAdminPassword.Length is > 0 and < 12)
            errors.Add("Authentication:InitialAdminPassword must be at least 12 characters.");
        if (options.SessionHours is < 1 or > 168)
            errors.Add("Authentication:SessionHours must be 1 to 168.");

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}

public class DataRetentionOptions
{
    public const string SectionName = "DataRetention";

    /// <summary>Flows, DNS names and connections. These hold addresses and grow fastest.</summary>
    public int FlowDays { get; set; } = 7;
    public int SnapshotDays { get; set; } = 90;

    /// <summary>Device checks and anomalies.</summary>
    public int HistoryDays { get; set; } = 30;
    public int AuditDays { get; set; } = 365;
    public int IdleConnectionSeconds { get; set; } = 120;
}

public class DataRetentionOptionsValidator : IValidateOptions<DataRetentionOptions>
{
    public ValidateOptionsResult Validate(string? name, DataRetentionOptions options) =>
        options is { FlowDays: >= 1, SnapshotDays: >= 1, HistoryDays: >= 1, AuditDays: >= 1, IdleConnectionSeconds: >= 10 }
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail("DataRetention: days must be at least 1 and IdleConnectionSeconds at least 10.");
}
