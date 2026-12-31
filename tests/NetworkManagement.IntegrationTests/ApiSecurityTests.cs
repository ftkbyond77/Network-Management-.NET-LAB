using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using NetworkManagement.Application.Users;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ApiSecurityTests(ApiFixture api)
{
    [Theory]
    [InlineData("api/v1/traffic/overview")]
    [InlineData("api/v1/network/collectors")]
    [InlineData("api/v1/devices")]
    [InlineData("api/v1/system/health")]
    [InlineData("api/v1/system/metrics")]
    [InlineData("api/v1/users")]
    [InlineData("hubs/dashboard")]
    public async Task Data_needs_a_login(string path) =>
        (await api.CreateClient().GetAsync(path)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task Health_probes_are_open_and_say_nothing_about_the_system()
    {
        var client = api.CreateClient();
        (await client.GetStringAsync("health/live")).Should().Be("Healthy");
        (await client.GetStringAsync("health/ready")).Should().Be("Healthy");
    }

    [Fact]
    public async Task The_session_cookie_is_protected()
    {
        var client = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false, BaseAddress = new Uri("https://localhost") });
        var response = await client.PostAsJsonAsync("api/v1/auth/login", new LoginRequest("admin", ApiFixture.AdminPassword));

        var cookie = response.Headers.GetValues("Set-Cookie").Single().ToLowerInvariant();
        cookie.Should().Contain("httponly").And.Contain("samesite=strict").And.Contain("secure");
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account()
    {
        var admin = await api.SignInAsync();
        await admin.PostAsJsonAsync("api/v1/users", new CreateUserRequest("lockme", "the-right-password", UserRole.Viewer), ApiFixture.Json);
        var client = api.CreateClient();

        for (var i = 0; i < 5; i++)
            (await client.PostAsJsonAsync("api/v1/auth/login", new LoginRequest("lockme", "wrong")))
                .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        (await client.PostAsJsonAsync("api/v1/auth/login", new LoginRequest("lockme", "the-right-password")))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Each_role_can_do_only_its_own_work()
    {
        var viewer = await api.SignInAsync(UserRole.Viewer);
        var op = await api.SignInAsync(UserRole.Operator);
        object device = new { ipAddress = "10.9.9.9", name = "Test", deviceType = "Server" };

        (await viewer.GetAsync("api/v1/traffic/overview")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await viewer.PostAsJsonAsync("api/v1/devices", device)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await viewer.PostAsync("api/v1/network/collectors/1/stop", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        (await op.PostAsJsonAsync("api/v1/devices", device)).StatusCode.Should().Be(HttpStatusCode.Created);
        (await op.PostAsJsonAsync("api/v1/devices", device)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await op.GetAsync("api/v1/users")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await op.GetAsync("api/v1/system/audit")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Users_cannot_send_traffic_and_collectors_cannot_read_it()
    {
        var admin = await api.SignInAsync();
        (await admin.PostAsJsonAsync("api/v1/ingest/heartbeat", new { })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var wrongKey = api.CreateClient();
        wrongKey.DefaultRequestHeaders.Add("X-Collector-Key", "wrong");
        (await wrongKey.PostAsJsonAsync("api/v1/ingest/heartbeat", new { })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        (await api.CreateCollector().GetAsync("api/v1/traffic/overview")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Disabling_a_user_ends_the_session()
    {
        var admin = await api.SignInAsync();
        var created = await (await admin.PostAsJsonAsync("api/v1/users",
                new CreateUserRequest("leaver", "a-long-test-password", UserRole.Viewer), ApiFixture.Json))
            .Content.ReadFromJsonAsync<UserInfo>(ApiFixture.Json);
        var leaver = await api.SignInAsync("leaver", "a-long-test-password");

        (await admin.PutAsJsonAsync($"api/v1/users/{created!.Id}", new UpdateUserRequest(UserRole.Viewer, false), ApiFixture.Json))
            .EnsureSuccessStatusCode();

        (await leaver.GetAsync("api/v1/devices")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task The_last_administrator_cannot_be_removed()
    {
        var admin = await api.SignInAsync();
        var users = await admin.GetFromJsonAsync<List<UserInfo>>("api/v1/users", ApiFixture.Json);
        var id = users!.Single(u => u.UserName == "admin").Id;

        (await admin.PutAsJsonAsync($"api/v1/users/{id}", new UpdateUserRequest(UserRole.Viewer, true), ApiFixture.Json))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Theory]
    [InlineData("minutes=0")]
    [InlineData("minutes=999999")]
    [InlineData("port=70000")]
    [InlineData("ip=not-an-address")]
    [InlineData("protocol=Banana")]
    [InlineData("from=2026-01-01T00:00:00Z")]
    [InlineData("from=2026-01-02T00:00:00Z&to=2026-01-01T00:00:00Z")]
    [InlineData("from=2025-01-01T00:00:00Z&to=2026-01-01T00:00:00Z")]
    public async Task Bad_filters_are_refused(string query)
    {
        var response = await (await api.SignInAsync()).GetAsync($"api/v1/traffic/overview?{query}");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
    }
}
