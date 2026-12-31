using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using NetworkManagement.API.Extensions;

namespace NetworkManagement.API.Security;

/// <summary>Collectors are programs, so they use a key in a header instead of a login.</summary>
public class CollectorKeyHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IOptions<PlatformAuthenticationOptions> settings)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "CollectorKey";
    public const string Header = "X-Collector-Key";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(Header, out var key))
            return Task.FromResult(AuthenticateResult.NoResult());

        // Hashing gives equal lengths; the comparison then takes the same time
        // for every wrong key, which gives an attacker nothing to measure.
        var given = SHA256.HashData(Encoding.UTF8.GetBytes(key.ToString()));
        var expected = SHA256.HashData(Encoding.UTF8.GetBytes(settings.Value.CollectorApiKey));

        if (!CryptographicOperations.FixedTimeEquals(given, expected))
            return Task.FromResult(AuthenticateResult.Fail("Wrong collector key."));

        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, "collector")], Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
    }
}
