using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NetworkManagement.Application.SecurityTesting;
using NetworkManagement.Application.Users;
using NetworkManagement.Domain.Enums;
using NetworkManagement.Infrastructure.Persistence;

namespace NetworkManagement.IntegrationTests;

/// <summary>Two-factor sign-in, encryption at rest, and targets that users add.</summary>
[Collection(ApiCollection.Name)]
public class ApiAccountTests(ApiFixture api)
{
    private const string Password = "a-long-test-password";

    private static byte[] FromBase32(string text)
    {
        var bits = string.Concat(text.Select(c => Convert.ToString("ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".IndexOf(c), 2).PadLeft(5, '0')));
        return Enumerable.Range(0, bits.Length / 8).Select(i => Convert.ToByte(bits.Substring(i * 8, 8), 2)).ToArray();
    }

    private Task<HttpResponseMessage> LoginAsync(string user, string? code) =>
        api.CreateClient().PostAsJsonAsync("api/v1/auth/login", new LoginRequest(user, Password, code));

    [Fact]
    public async Task Two_factor_sign_in_works_from_setup_to_reset()
    {
        var admin = await api.SignInAsync();
        var created = await (await admin.PostAsJsonAsync("api/v1/users", new CreateUserRequest("careful", Password, UserRole.Viewer), ApiFixture.Json))
            .Content.ReadFromJsonAsync<UserInfo>(ApiFixture.Json);
        var user = await api.SignInAsync("careful", Password);

        var setup = (await (await user.PostAsync("api/v1/auth/two-factor/setup", null)).Content.ReadFromJsonAsync<TwoFactorSetup>())!;
        setup.Uri.Should().StartWith("otpauth://totp/").And.Contain(setup.Secret);
        var secret = FromBase32(setup.Secret);
        var step = OneTimePassword.GetStep(DateTime.UtcNow);

        (await user.PostAsJsonAsync("api/v1/auth/two-factor/enable", new TwoFactorCodeRequest("nope"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await LoginAsync("careful", null)).StatusCode.Should().Be(HttpStatusCode.OK, "it is not on before the first code");

        var enabled = await user.PostAsJsonAsync("api/v1/auth/two-factor/enable", new TwoFactorCodeRequest(OneTimePassword.GetCode(secret, step)));
        var recovery = (await enabled.Content.ReadFromJsonAsync<List<string>>())!;
        recovery.Should().HaveCount(8);

        var withoutCode = await LoginAsync("careful", null);
        withoutCode.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await withoutCode.Content.ReadAsStringAsync()).Should().Contain("\"needsCode\":true");
        (await LoginAsync("careful", OneTimePassword.GetCode(secret, step))).StatusCode.Should().Be(HttpStatusCode.Unauthorized, "the code was used before");
        (await LoginAsync("careful", OneTimePassword.GetCode(secret, step + 1))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await LoginAsync("careful", recovery[0])).StatusCode.Should().Be(HttpStatusCode.OK);
        (await LoginAsync("careful", recovery[0])).StatusCode.Should().Be(HttpStatusCode.Unauthorized, "a recovery code works once");

        await using (var scope = api.Services.CreateAsyncScope())
        {
            var stored = await scope.ServiceProvider.GetRequiredService<PlatformDbContext>().Users.SingleAsync(u => u.UserName == "careful");
            stored.TwoFactorSecret.Should().NotContain(setup.Secret).And.NotContain(Convert.ToBase64String(secret));
            stored.RecoveryCodes.Should().HaveCount(7).And.NotContain(recovery[1]);
        }

        (await user.PostAsync($"api/v1/users/{created!.Id}/reset-two-factor", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await admin.PostAsync($"api/v1/users/{created.Id}/reset-two-factor", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await LoginAsync("careful", null)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Keys_in_the_database_are_encrypted()
    {
        await api.SignInAsync();
        await using var scope = api.Services.CreateAsyncScope();
        var keys = await scope.ServiceProvider.GetRequiredService<PlatformDbContext>().DataProtectionKeys.ToListAsync();

        keys.Should().NotBeEmpty().And.OnlyContain(k => k.Xml!.Contains("AES-256-GCM") && !k.Xml.Contains("<masterKey"));
    }

    private static CreateTargetRequest Target(string name, string host, bool hasPermission = true, string? url = null) =>
        new(name, host, [], url, null, hasPermission);

    [Fact]
    public async Task Private_targets_need_an_administrator_and_a_confirmation()
    {
        var admin = await api.SignInAsync();
        var op = await api.SignInAsync(UserRole.Operator);
        const string path = "api/v1/security/targets";

        (await op.PostAsJsonAsync(path, Target("mine", "127.0.0.1"))).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await admin.PostAsJsonAsync(path, Target("mine", "127.0.0.1", hasPermission: false))).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await admin.PostAsJsonAsync(path, Target("Lab", "127.0.0.1"))).StatusCode.Should().Be(HttpStatusCode.Conflict, "the name is taken");
        (await admin.PostAsJsonAsync(path, Target("metadata", "169.254.169.254"))).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await admin.PostAsJsonAsync(path, Target("a", "http://x/"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.PostAsJsonAsync(path, Target("a", "127.0.0.1", url: "http://evil.test/"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var response = await admin.PostAsJsonAsync(path, Target("mine", "127.0.0.1", url: api.LabUrl));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var target = (await response.Content.ReadFromJsonAsync<TargetView>(ApiFixture.Json))!;
        target.Should().Match<TargetView>(t => t.Scope == TargetScope.Private && t.IsVerified && t.LockedTests.Count == 0);

        (await op.PostAsJsonAsync("api/v1/security/scans", new StartTestRequest("mine", SecurityTestType.HttpAvailability), ApiFixture.Json))
            .StatusCode.Should().Be(HttpStatusCode.Accepted);
        (await op.DeleteAsync($"{path}/{target.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Public_targets_allow_only_light_tests_until_ownership_is_proven()
    {
        // An address instead of a name, so this test needs no internet.
        var op = await api.SignInAsync(UserRole.Operator);
        var target = (await (await op.PostAsJsonAsync("api/v1/security/targets", Target("somebody", "8.8.8.8", hasPermission: false)))
            .Content.ReadFromJsonAsync<TargetView>(ApiFixture.Json))!;

        target.IsVerified.Should().BeFalse();
        target.AvailableTests.Should().Contain(SecurityTestType.TlsCertificate).And.NotContain(SecurityTestType.PortReachability);
        target.LockedTests.Should().Contain(SecurityTestType.PortReachability).And.Contain(SecurityTestType.TrafficGeneration);
        target.Proof!.DnsName.Should().Be("_netmgmt-challenge.8.8.8.8");

        (await op.PostAsJsonAsync("api/v1/security/scans", new StartTestRequest("somebody", SecurityTestType.PortReachability), ApiFixture.Json))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
    }
}
