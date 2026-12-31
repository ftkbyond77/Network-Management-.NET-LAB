using Microsoft.Extensions.Options;

namespace NetworkManagement.Worker;

public class CollectorOptions
{
    public const string SectionName = "Collector";

    /// <summary>Shown in the dashboard. Must be unique for each collector.</summary>
    public string Name { get; set; } = Environment.MachineName;

    public string ApiBaseUrl { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Allows plain HTTP to another host. Only for a private container network.</summary>
    public bool AllowInsecureHttp { get; set; }

    /// <summary>
    /// Certificate file of the platform, when it was not issued by a public
    /// authority. Exactly this certificate is accepted and no other.
    /// </summary>
    public string TrustedCertificate { get; set; } = string.Empty;

    /// <summary>
    /// Also reads traffic of other computers. This only shows more on a mirror
    /// (SPAN) port or a hub, and only on a network you may monitor.
    /// </summary>
    public bool Promiscuous { get; set; }

    public int WindowSeconds { get; set; } = 5;
    public int HeartbeatSeconds { get; set; } = 2;
    public int ChannelCapacity { get; set; } = 50_000;
    public int MaxFlowsPerWindow { get; set; } = 2_000;

    /// <summary>Batches kept while the API is unreachable. The oldest is discarded first.</summary>
    public int MaxPendingBatches { get; set; } = 240;
}

public class CollectorOptionsValidator : IValidateOptions<CollectorOptions>
{
    public ValidateOptionsResult Validate(string? name, CollectorOptions options)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(options.Name) || options.Name.Length > 100)
            errors.Add("Collector:Name is required, up to 100 characters.");

        if (options.ApiKey.Length < 32)
            errors.Add("Collector:ApiKey must be at least 32 characters. See docs/deployment/native-collector.md.");

        if (!Uri.TryCreate(options.ApiBaseUrl, UriKind.Absolute, out var url)
            || (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps))
            errors.Add("Collector:ApiBaseUrl must be an http or https address.");
        else if (url.Scheme == Uri.UriSchemeHttp && !url.IsLoopback && !options.AllowInsecureHttp)
            errors.Add("Collector:ApiBaseUrl must use https, because the API key would be readable on the network.");

        if (options.TrustedCertificate.Length > 0 && !File.Exists(options.TrustedCertificate))
            errors.Add($"Collector:TrustedCertificate was not found: {options.TrustedCertificate}");

        if (options.WindowSeconds is < 1 or > 60) errors.Add("Collector:WindowSeconds must be 1 to 60.");
        if (options.HeartbeatSeconds is < 1 or > 60) errors.Add("Collector:HeartbeatSeconds must be 1 to 60.");
        if (options.ChannelCapacity < 100) errors.Add("Collector:ChannelCapacity must be at least 100.");
        if (options.MaxFlowsPerWindow is < 10 or > 5000) errors.Add("Collector:MaxFlowsPerWindow must be 10 to 5000.");
        if (options.MaxPendingBatches < 1) errors.Add("Collector:MaxPendingBatches must be at least 1.");

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
