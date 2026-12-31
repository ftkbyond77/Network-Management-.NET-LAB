using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using NetworkManagement.Application.Users;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.IntegrationTests;

/// <summary>Runs the real API in memory against a new SQL Server database.</summary>
public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Test values for this in-memory server only.
    public const string AdminPassword = "integration-test-admin";
    public const string EncryptionKey = "integration-test-encryption-key-012345678";
    public const string CollectorKey = "integration-test-collector-key-0123456789";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly DatabaseFixture _database = new();

    /// <summary>The session cookie is only sent over HTTPS.</summary>
    public ApiFixture() => ClientOptions.BaseAddress = new Uri("https://localhost");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Platform", _database.ConnectionString);
        builder.UseSetting("Authentication:InitialAdminPassword", AdminPassword);
        builder.UseSetting("Authentication:CollectorApiKey", CollectorKey);
        builder.UseSetting("Authentication:DataEncryptionKey", EncryptionKey);
        builder.UseSetting("RateLimits:LoginsPerMinute", "1000");
        builder.UseSetting("SecurityTesting:AllowedNetworks:0", "127.0.0.0/8");
        builder.UseSetting("SecurityTesting:AllowedNetworks:1", "::1/128");
        AddTarget(0, "Lab", "localhost");
        AddTarget(1, "Outside", "192.0.2.1");
        builder.UseSetting("Serilog:MinimumLevel:Default", "Warning");

        void AddTarget(int index, string name, string host)
        {
            var port = new Uri(LabUrl).Port;
            var key = $"SecurityTesting:Targets:{index}";
            builder.UseSetting($"{key}:Name", name);
            builder.UseSetting($"{key}:Host", host);
            builder.UseSetting($"{key}:Ports:0", port.ToString());
            builder.UseSetting($"{key}:Ports:1", "1");
            builder.UseSetting($"{key}:HttpUrl", $"http://{host}:{port}/");
            builder.UseSetting($"{key}:DownloadUrl", $"http://{host}:{port}/download");
        }
    }

    /// <summary>A small web server on this computer that the lab tests may use.</summary>
    private readonly WebApplication _lab = WebApplication.CreateSlimBuilder().Build();

    public string LabUrl => _lab.Urls.Single();

    public async Task InitializeAsync()
    {
        _lab.Urls.Add("http://127.0.0.1:0");
        _lab.MapGet("/", (HttpResponse response) =>
        {
            response.Headers.ContentSecurityPolicy = "default-src 'self'; frame-ancestors 'none'";
            response.Headers.XContentTypeOptions = "nosniff";
            return "hello";
        });
        _lab.MapGet("/download", () => Results.Bytes(new byte[5_000_000]));
        // A redirect must never lead a test to another host.
        _lab.MapGet("/away", () => Results.Redirect("http://192.0.2.1/"));
        await _lab.StartAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _lab.DisposeAsync();
        await _database.DisposeAsync();
    }

    public HttpClient CreateCollector()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Collector-Key", CollectorKey);
        return client;
    }

    public async Task<HttpClient> SignInAsync(string userName = "admin", string password = AdminPassword)
    {
        var client = CreateClient();
        (await client.PostAsJsonAsync("api/v1/auth/login", new LoginRequest(userName, password)))
            .EnsureSuccessStatusCode();
        return client;
    }

    /// <summary>Creates a user with the role and signs in.</summary>
    public async Task<HttpClient> SignInAsync(UserRole role)
    {
        var name = $"{role}-{Guid.NewGuid():N}"[..20];
        const string password = "a-long-test-password";
        var admin = await SignInAsync();
        (await admin.PostAsJsonAsync("api/v1/users", new CreateUserRequest(name, password, role), Json))
            .EnsureSuccessStatusCode();
        return await SignInAsync(name, password);
    }
}

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "Api";
}
