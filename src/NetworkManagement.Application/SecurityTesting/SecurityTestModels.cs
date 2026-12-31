using System.Net;
using FluentValidation;
using Microsoft.Extensions.Options;
using NetworkManagement.Application.Traffic;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Application.SecurityTesting;

public class SecurityTestingOptions
{
    public const string SectionName = "SecurityTesting";

    public bool Enabled { get; set; } = true;

    /// <summary>Every test ends after this time, whatever it is doing.</summary>
    public int MaxSeconds { get; set; } = 60;
    public int MaxRequestsPerSecond { get; set; } = 10;

    /// <summary>
    /// Second lock besides the target list: a target name must also resolve to
    /// an address in one of these ranges at the moment of the test.
    /// </summary>
    public List<string> AllowedNetworks { get; set; } = [];
    public List<TestTarget> Targets { get; set; } = [];
}

public class TestTarget
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Host { get; set; } = string.Empty;
    public List<int> Ports { get; set; } = [];
    public string? HttpUrl { get; set; }
    public string? DownloadUrl { get; set; }

    public static bool IsOnHost(string url, string host) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"
        && uri.Host.Trim('[', ']').Equals(host.Trim(), StringComparison.OrdinalIgnoreCase);
}

public class SecurityTestingOptionsValidator : IValidateOptions<SecurityTestingOptions>
{
    public ValidateOptionsResult Validate(string? name, SecurityTestingOptions options)
    {
        var errors = new List<string>();

        if (options.MaxSeconds is < 5 or > 300) errors.Add("SecurityTesting:MaxSeconds must be 5 to 300.");
        if (options.MaxRequestsPerSecond is < 1 or > 50) errors.Add("SecurityTesting:MaxRequestsPerSecond must be 1 to 50.");

        errors.AddRange(options.AllowedNetworks
            .Where(n => !IPNetwork.TryParse(n, out _))
            .Select(n => $"SecurityTesting:AllowedNetworks has an invalid range: '{n}'."));

        foreach (var target in options.Targets)
        {
            if (string.IsNullOrWhiteSpace(target.Name) || string.IsNullOrWhiteSpace(target.Host))
                errors.Add("SecurityTesting:Targets: every target needs a Name and a Host.");
            if (target.Ports.Count > 50 || target.Ports.Exists(p => p is < 1 or > 65535))
                errors.Add($"SecurityTesting: target '{target.Name}' may have up to 50 ports from 1 to 65535.");

            // The URL must point at the target itself, or it would get around the address check.
            foreach (var url in new[] { target.HttpUrl, target.DownloadUrl }.OfType<string>())
                if (!TestTarget.IsOnHost(url, target.Host))
                    errors.Add($"SecurityTesting: '{url}' must be an http address on the host '{target.Host}'.");
        }

        if (options.Targets.GroupBy(t => t.Name).Any(g => g.Count() > 1))
            errors.Add("SecurityTesting: target names must be different.");

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}

public record StartTestRequest(string TargetName, SecurityTestType Type);

public class StartTestValidator : AbstractValidator<StartTestRequest>
{
    public StartTestValidator()
    {
        RuleFor(r => r.TargetName).NotEmpty().MaximumLength(100);
        RuleFor(r => r.Type).IsInEnum();
    }
}

public interface ISecurityTestService
{
    Task<SecurityTest> StartAsync(StartTestRequest request, string userName, CancellationToken cancellationToken);
    Task CancelAsync(int id, CancellationToken cancellationToken);
    Task<PagedResult<SecurityTest>> GetAsync(PageRequest page, CancellationToken cancellationToken);
    Task<SecurityTest> GetByIdAsync(int id, CancellationToken cancellationToken);
}

/// <summary>What a test may use: a checked address, and a way to report steps.</summary>
public record TestContext(
    TestTarget Target,
    IPAddress Address,
    SecurityTestingOptions Options,
    Func<SecurityTestResult, Task> SaveAsync)
{
    /// <param name="advice">What the result means, or how to improve it.</param>
    public Task ReportAsync(string step, bool success, double? durationMs, string detail, string? advice = null) =>
        SaveAsync(new SecurityTestResult
        {
            TimeUtc = DateTime.UtcNow,
            Step = Shorten(step, 100),
            Success = success,
            DurationMs = durationMs,
            Detail = Shorten(detail, 500),
            Advice = advice is null ? null : Shorten(advice, 500)
        });

    private static string Shorten(string text, int length) => text.Length <= length ? text : text[..length];
}

/// <summary>
/// One kind of test. Tools such as Nmap or OWASP ZAP could be added as new
/// implementations; they are NOT IMPLEMENTED.
/// </summary>
public interface INetworkTest
{
    SecurityTestType Type { get; }

    /// <summary>
    /// True for tests that do more than an ordinary visitor. A public target
    /// must then be proven to belong to the user.
    /// </summary>
    bool NeedsPermission { get; }
    bool IsAvailableFor(TestTarget target);

    /// <returns>One sentence for people. Throwing means the test failed.</returns>
    Task<string> RunAsync(TestContext context, CancellationToken cancellationToken);
}

public class TestFailedException(string message) : Exception(message);
