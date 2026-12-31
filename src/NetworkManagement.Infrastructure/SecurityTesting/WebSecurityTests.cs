using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using NetworkManagement.Application.SecurityTesting;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Infrastructure.SecurityTesting;

/// <summary>Reads the certificate and finds out which TLS versions the server accepts.</summary>
public class TlsCertificateTest : INetworkTest
{
    private const int WarnDays = 14;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private sealed record Handshake(
        SslProtocols Protocol, TlsCipherSuite Cipher, X509Certificate2 Certificate, SslPolicyErrors Errors,
        string ChainProblems, double Ms) : IDisposable
    {
        public void Dispose() => Certificate.Dispose();
    }

    public SecurityTestType Type => SecurityTestType.TlsCertificate;
    public bool NeedsPermission => false;
    public bool IsAvailableFor(TestTarget target) => target.HttpUrl?.StartsWith("https://", StringComparison.OrdinalIgnoreCase) == true;

    public async Task<string> RunAsync(TestContext context, CancellationToken cancellationToken)
    {
        var port = new Uri(context.Target.HttpUrl!).Port;
        using var best = await ConnectAsync(context, port, SslProtocols.None, cancellationToken);
        var certificate = best.Certificate;
        var daysLeft = (certificate.NotAfter.ToUniversalTime() - DateTime.UtcNow).TotalDays;

        await context.ReportAsync("Encrypted connection", true, best.Ms, $"{Name(best.Protocol)}, {best.Cipher}",
            "The best TLS version and cipher that both sides know.");
        await context.ReportAsync("Name matches", !best.Errors.HasFlag(SslPolicyErrors.RemoteCertificateNameMismatch), null,
            $"Issued to {Names(certificate)}",
            "The certificate must list the name in the address bar. Otherwise it could belong to somebody else.");
        await context.ReportAsync("Trusted issuer", !best.Errors.HasFlag(SslPolicyErrors.RemoteCertificateChainErrors), null,
            $"Issued by {certificate.GetNameInfo(X509NameType.SimpleName, forIssuer: true)}{best.ChainProblems}",
            "Browsers trust a certificate when a known authority signed it. A self-signed one gives a warning.");
        await context.ReportAsync("Validity", daysLeft > WarnDays, null,
            $"From {certificate.NotBefore.ToUniversalTime():yyyy-MM-dd} to {certificate.NotAfter.ToUniversalTime():yyyy-MM-dd}, {daysLeft:F0} days left",
            $"Renew it at least {WarnDays} days before it ends, best automatically.");
        await context.ReportAsync("Key", IsStrong(certificate), null,
            $"{KeyText(certificate)}, signature {certificate.SignatureAlgorithm.FriendlyName}",
            "RSA keys need 2048 bits or more, elliptic curve keys 256 bits or more. SHA-1 signatures are no longer safe.");

        await CheckVersionAsync(SslProtocols.Tls13, shouldWork: true, "The newest version: faster, and every session has its own key.");
        await CheckVersionAsync(SslProtocols.Tls12, shouldWork: true, "Still safe, and needed by some older programs.");
#pragma warning disable SYSLIB0039, CA5397 // Old versions are the point of this check.
        await CheckVersionAsync(SslProtocols.Tls11, shouldWork: false, "Withdrawn in 2021 because of known weaknesses. A server should refuse it.");
        await CheckVersionAsync(SslProtocols.Tls, shouldWork: false, "Withdrawn in 2021 because of known weaknesses. A server should refuse it.");
#pragma warning restore SYSLIB0039, CA5397

        if (best.Errors != SslPolicyErrors.None)
            throw new TestFailedException($"Browsers will not trust this certificate: {best.Errors}{best.ChainProblems}.");
        if (daysLeft <= WarnDays)
            throw new TestFailedException($"The certificate ends in {daysLeft:F0} days.");

        return $"Trusted certificate, {daysLeft:F0} days left, {Name(best.Protocol)}.";

        async Task CheckVersionAsync(SslProtocols version, bool shouldWork, string advice)
        {
            string detail;
            bool accepted;
            double? ms = null;

            try
            {
                using var result = await ConnectAsync(context, port, version, cancellationToken);
                (accepted, ms, detail) = (true, result.Ms, $"Accepted, {result.Cipher}");
            }
            catch (Exception ex) when (ex is AuthenticationException or IOException or SocketException or TestFailedException)
            {
                // The computer that runs the test may refuse old versions by itself.
                (accepted, detail) = (false, shouldWork ? "Not accepted" : "Not accepted (or not available on the testing computer)");
            }

            await context.ReportAsync($"Version {Name(version)}", accepted == shouldWork, ms, detail, advice);
        }
    }

    private static async Task<Handshake> ConnectAsync(
        TestContext context, int port, SslProtocols version, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(Timeout);
        using var client = new TcpClient(context.Address.AddressFamily);
        var errors = SslPolicyErrors.None;
        var problems = "";

        try
        {
            var clock = Stopwatch.StartNew();
            await client.ConnectAsync(context.Address, port, limit.Token);
            await using var stream = new SslStream(client.GetStream());
            await stream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = context.Target.Host,
                EnabledSslProtocols = version,
                // Accepting everything is right here: the certificate is the thing to
                // examine, and nothing is sent over the connection.
                RemoteCertificateValidationCallback = (_, _, chain, found) =>
                {
                    errors = found;
                    var states = chain?.ChainStatus.Select(s => s.Status.ToString()).Distinct().ToList() ?? [];
                    if (states.Count > 0) problems = $" ({string.Join(", ", states)})";
                    return true;
                }
            }, limit.Token);

            return new Handshake(
                stream.SslProtocol, stream.NegotiatedCipherSuite, new X509Certificate2(stream.RemoteCertificate!),
                errors, problems, clock.Elapsed.TotalMilliseconds);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TestFailedException($"No answer on port {port} within {Timeout.TotalSeconds:F0} seconds.");
        }
    }

    private static bool IsStrong(X509Certificate2 certificate)
    {
        using var rsa = certificate.GetRSAPublicKey();
        using var ec = certificate.GetECDsaPublicKey();
        return (rsa?.KeySize ?? 2048) >= 2048 && (ec?.KeySize ?? 256) >= 256
            && certificate.SignatureAlgorithm.FriendlyName?.Contains("sha1", StringComparison.OrdinalIgnoreCase) != true;
    }

    private static string KeyText(X509Certificate2 certificate)
    {
        using var rsa = certificate.GetRSAPublicKey();
        using var ec = certificate.GetECDsaPublicKey();
        return rsa is not null ? $"RSA {rsa.KeySize} bits" : ec is not null ? $"Elliptic curve {ec.KeySize} bits" : certificate.PublicKey.Oid.FriendlyName ?? "Other";
    }

    private static string Names(X509Certificate2 certificate)
    {
        var names = certificate.Extensions.OfType<X509SubjectAlternativeNameExtension>().SelectMany(e => e.EnumerateDnsNames()).ToList();
        if (names.Count == 0) return certificate.GetNameInfo(X509NameType.SimpleName, forIssuer: false);
        return string.Join(", ", names.Take(5)) + (names.Count > 5 ? $" and {names.Count - 5} more" : "");
    }

    private static string Name(SslProtocols version) => version.ToString() switch
    {
        "Tls13" => "TLS 1.3",
        "Tls12" => "TLS 1.2",
        "Tls11" => "TLS 1.1",
        "Tls" => "TLS 1.0",
        var other => other
    };
}

/// <summary>One ordinary request; the answer shows which protections the website turns on in browsers.</summary>
public class SecurityHeadersTest : INetworkTest
{
    public SecurityTestType Type => SecurityTestType.SecurityHeaders;
    public bool NeedsPermission => false;
    public bool IsAvailableFor(TestTarget target) => target.HttpUrl is not null;

    public async Task<string> RunAsync(TestContext context, CancellationToken cancellationToken)
    {
        using var http = ProbeTools.CreateHttpClient(context.Address);
        var clock = Stopwatch.StartNew();
        using var response = await http.GetAsync(context.Target.HttpUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var isHttps = response.RequestMessage!.RequestUri!.Scheme == Uri.UriSchemeHttps;
        int good = 0, total = 0;

        await context.ReportAsync("Request", true, clock.Elapsed.TotalMilliseconds,
            $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}"
            + (response.Headers.Location is { } location ? $", leads to {location}" : ""),
            response.Headers.Location is null ? null : "Redirects are not followed. For the final page, add its address as a target.");

        await CheckAsync("Encrypted address", isHttps, isHttps ? "https" : "http",
            "Without HTTPS everyone on the way can read and change the page.");
        await CheckHeaderAsync("Strict-Transport-Security",
            "Tells browsers to use only HTTPS from now on, even when a link says http.", when: isHttps);

        var policy = Find("Content-Security-Policy");
        await CheckAsync("Content-Security-Policy", policy is not null, policy ?? "Missing",
            "Lists where scripts may come from. The best protection when an attacker manages to insert a script (XSS).");
        await CheckAsync("Clickjacking protection",
            Find("X-Frame-Options") is not null || policy?.Contains("frame-ancestors", StringComparison.OrdinalIgnoreCase) == true,
            Find("X-Frame-Options") ?? (policy?.Contains("frame-ancestors", StringComparison.OrdinalIgnoreCase) == true ? "frame-ancestors" : "Missing"),
            "Stops other websites from showing this page inside their own, under invisible buttons.");
        await CheckHeaderAsync("X-Content-Type-Options", "The value nosniff stops browsers from guessing that an uploaded file is a script.");
        await CheckHeaderAsync("Referrer-Policy", "Limits what other websites learn about the page that a visitor came from.");
        await CheckHeaderAsync("Permissions-Policy", "Turns off camera, microphone and other functions that the page does not need.");

        var version = new[] { "Server", "X-Powered-By", "X-AspNet-Version" }.Select(Find).FirstOrDefault(v => v?.Any(char.IsAsciiDigit) == true);
        await CheckAsync("No version numbers", version is null, version ?? "None shown",
            "A version number tells attackers which known weaknesses to try first.");

        if (response.Headers.TryGetValues("Set-Cookie", out var cookies))
            foreach (var cookie in cookies.Take(10))
            {
                var missing = new[] { "Secure", "HttpOnly", "SameSite" }
                    .Where(flag => !cookie.Contains(flag, StringComparison.OrdinalIgnoreCase)).ToList();
                // The value may be somebody's session, so only the name is shown.
                await CheckAsync($"Cookie {cookie.Split('=')[0]}", missing.Count == 0,
                    missing.Count == 0 ? "Secure, HttpOnly, SameSite" : $"Missing: {string.Join(", ", missing)}",
                    "Secure: only over HTTPS. HttpOnly: scripts cannot read it. SameSite: other websites cannot send it.");
            }

        return good * 2 >= total
            ? $"{good} of {total} protections are in place."
            : throw new TestFailedException($"Only {good} of {total} protections are in place.");

        string? Find(string name) => response.Headers.TryGetValues(name, out var values) ? string.Join("; ", values) : null;

        async Task CheckHeaderAsync(string name, string advice, bool when = true)
        {
            if (when) await CheckAsync(name, Find(name) is not null, Find(name) ?? "Missing", advice);
        }

        async Task CheckAsync(string step, bool isGood, string detail, string advice)
        {
            total++;
            if (isGood) good++;
            await context.ReportAsync(step, isGood, null, detail, advice);
        }
    }
}
