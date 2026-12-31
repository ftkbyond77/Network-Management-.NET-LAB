using System.Security.Claims;
using System.Text.Json.Serialization;
using DnsClient;
using FluentValidation;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using NetworkManagement.API.BackgroundServices;
using NetworkManagement.API.HealthChecks;
using NetworkManagement.API.Hubs;
using NetworkManagement.API.Middleware;
using NetworkManagement.API.Security;
using NetworkManagement.Application.Anomalies;
using NetworkManagement.Application.Auditing;
using NetworkManagement.Application.Collectors;
using NetworkManagement.Application.Configuration;
using NetworkManagement.Application.Interfaces;
using NetworkManagement.Application.Observability;
using NetworkManagement.Application.Realtime;
using NetworkManagement.Application.SecurityTesting;
using NetworkManagement.Application.Services;
using NetworkManagement.Application.Traffic;
using NetworkManagement.Application.Users;
using NetworkManagement.Application.Validators;
using NetworkManagement.Domain.Enums;
using NetworkManagement.Infrastructure.Anomalies;
using NetworkManagement.Infrastructure.Auditing;
using NetworkManagement.Infrastructure.Collectors;
using NetworkManagement.Infrastructure.Identity;
using NetworkManagement.Infrastructure.Monitoring;
using NetworkManagement.Infrastructure.Persistence;
using NetworkManagement.Infrastructure.Persistence.Repositories;
using NetworkManagement.Infrastructure.SecurityTesting;
using NetworkManagement.Infrastructure.TrafficAnalysis;

namespace NetworkManagement.API.Extensions;

public static class ServiceExtensions
{
    public const string ReadyTag = "ready";

    public static IServiceCollection AddPlatformServices(this IServiceCollection services)
    {
        services.AddDbContext<PlatformDbContext>((provider, options) =>
        {
            // Read here, not at registration, so tests can replace the setting.
            var connection = provider.GetRequiredService<IConfiguration>().GetConnectionString("Platform");
            if (string.IsNullOrWhiteSpace(connection))
                throw new InvalidOperationException("ConnectionStrings:Platform is not set.");

            options.UseSqlServer(connection, sql => sql.EnableRetryOnFailure());
        });

        services.AddMemoryCache(options => options.SizeLimit = 1000);
        services.AddValidatorsFromAssemblyContaining<CreateDeviceValidator>();
        services.AddSingleton<IRealtimeNotifier, SignalRNotifier>();
        services.AddSingleton<PlatformMetrics>();
        services.AddSingleton<ISocketSnapshots, SocketSnapshots>();
        services.AddSingleton<LiveTraffic>();
        services.AddSingleton<ILookupClient>(new LookupClient(new LookupClientOptions { Timeout = TimeSpan.FromSeconds(3), UseCache = false }));

        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IAuditTrail, SqlAuditTrail>();
        services.AddScoped<ICollectorService, CollectorService>();
        services.AddScoped<ITrafficStore, SqlTrafficStore>();
        services.AddScoped<ITrafficQueries, SqlTrafficQueries>();
        services.AddScoped<IDeviceRepository, SqlDeviceRepository>();
        services.AddScoped<IPacketAnalyzer, PacketAnalyzer>();
        services.AddScoped<INetworkDeviceService, PingDeviceService>();
        services.AddScoped<NetworkMonitoringService>();

        services.AddScoped<IAnomalyService, AnomalyService>();
        services.AddSingleton<IAnomalyDetector, TrafficSpikeDetector>();
        services.AddSingleton<IAnomalyDetector, HighBandwidthDetector>();
        services.AddSingleton<IAnomalyDetector, PortScanDetector>();
        services.AddSingleton<IAnomalyDetector, ConnectionFrequencyDetector>();
        services.AddSingleton<IAnomalyDetector, UnansweredConnectionsDetector>();
        services.AddSingleton<IAnomalyDetector, ProtocolDistributionDetector>();

        services.AddSingleton<SecurityTestQueue>();
        services.AddScoped<ISecurityTestService, SecurityTestService>();
        services.AddScoped<ISecurityTargetService, SecurityTargetService>();
        services.AddScoped<SecurityTestRunner>();
        services.AddScoped<INetworkTest, PingTest>();
        services.AddScoped<INetworkTest, LatencyTest>();
        services.AddScoped<INetworkTest, TcpConnectionTest>();
        services.AddScoped<INetworkTest, PortReachabilityTest>();
        services.AddScoped<INetworkTest, DnsResolutionTest>();
        services.AddScoped<INetworkTest, HttpAvailabilityTest>();
        services.AddScoped<INetworkTest, TlsCertificateTest>();
        services.AddScoped<INetworkTest, SecurityHeadersTest>();
        services.AddScoped<INetworkTest, ThroughputTest>();
        services.AddScoped<INetworkTest, TrafficGenerationTest>();
        services.AddScoped<INetworkTest, PacketCaptureTest>();

        services.AddHostedService<AnomalyMonitor>();
        services.AddHostedService<SecurityTestWorker>();
        services.AddHostedService<DeviceMonitor>();
        services.AddHostedService<DataMaintenance>();

        services.AddHealthChecks()
            .AddDbContextCheck<PlatformDbContext>("database", tags: [ReadyTag])
            .AddCheck<CollectorHealthCheck>("collectors");
        // Without a limit, a missing database keeps the answer waiting for half a minute.
        services.Configure<HealthCheckServiceOptions>(options =>
        {
            foreach (var check in options.Registrations) check.Timeout = TimeSpan.FromSeconds(4);
        });

        return services;
    }

    public static IServiceCollection AddPlatformOptions(this IServiceCollection services)
    {
        services.AddSingleton<IValidateOptions<PlatformAuthenticationOptions>, AuthenticationOptionsValidator>();
        services.AddOptions<PlatformAuthenticationOptions>()
            .BindConfiguration(PlatformAuthenticationOptions.SectionName).ValidateOnStart();

        services.AddSingleton<IValidateOptions<DataRetentionOptions>, DataRetentionOptionsValidator>();
        services.AddOptions<DataRetentionOptions>()
            .BindConfiguration(DataRetentionOptions.SectionName).ValidateOnStart();

        services.AddSingleton<IValidateOptions<AnomalyDetectionOptions>, AnomalyDetectionOptionsValidator>();
        services.AddOptions<AnomalyDetectionOptions>()
            .BindConfiguration(AnomalyDetectionOptions.SectionName).ValidateOnStart();

        services.AddSingleton<IValidateOptions<SecurityTestingOptions>, SecurityTestingOptionsValidator>();
        services.AddOptions<SecurityTestingOptions>()
            .BindConfiguration(SecurityTestingOptions.SectionName).ValidateOnStart();

        services.AddSingleton<IValidateOptions<NetworkMonitoringOptions>>(
            new NetworkMonitoringOptionsValidator(requireDevices: false));
        services.AddOptions<NetworkMonitoringOptions>()
            .BindConfiguration(NetworkMonitoringOptions.SectionName).ValidateOnStart();

        return services;
    }

    public static IServiceCollection AddPlatformWeb(this IServiceCollection services)
    {
        services.AddControllers().AddJsonOptions(json =>
            json.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        services.AddSignalR().AddJsonProtocol(json =>
            json.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        services.AddProblemDetails();
        services.AddExceptionHandler<PlatformExceptionHandler>();
        services.AddPlatformRateLimits();
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options => options.SwaggerDoc("v1", new() { Title = "Network Management API", Version = "v1" }));
        services.AddCors();
        return services;
    }

    public static IServiceCollection AddPlatformSecurity(this IServiceCollection services)
    {
        services.AddDataProtection().SetApplicationName("NetworkManagement").PersistKeysToDbContext<PlatformDbContext>();
        services.AddOptions<KeyManagementOptions>().Configure<IOptions<PlatformAuthenticationOptions>>(
            (keys, settings) => keys.XmlEncryptor = new KeyEncryptor(settings));

        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                // Scripts cannot read it, and other sites cannot send it.
                options.Cookie.HttpOnly = true;
                // Only over HTTPS. Browsers make an exception for localhost during development.
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.SlidingExpiration = true;
                // This is an API: answer with a status code, not a redirect to a page.
                options.Events.OnRedirectToLogin = context => SetStatus(context.Response, StatusCodes.Status401Unauthorized);
                options.Events.OnRedirectToAccessDenied = context => SetStatus(context.Response, StatusCodes.Status403Forbidden);
                options.Events.OnValidatePrincipal = ValidateSessionAsync;
            })
            .AddScheme<AuthenticationSchemeOptions, CollectorKeyHandler>(CollectorKeyHandler.SchemeName, null);

        services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
            .Configure<IOptions<PlatformAuthenticationOptions>, IHostEnvironment>((cookie, settings, environment) =>
            {
                cookie.ExpireTimeSpan = TimeSpan.FromHours(settings.Value.SessionHours);
                // Browsers accept a name with __Host- only over HTTPS and from this exact host,
                // so a neighbouring site cannot plant its own cookie. Development uses plain http.
                cookie.Cookie.Name = environment.IsDevelopment() ? "nm.session" : "__Host-nm.session";
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.Operator, policy => policy.RequireRole(Policies.OperatorRoles))
            .AddPolicy(Policies.Admin, policy => policy.RequireRole(nameof(UserRole.Admin)))
            .AddPolicy(Policies.Collector, policy => policy
                .AddAuthenticationSchemes(CollectorKeyHandler.SchemeName).RequireAuthenticatedUser());

        return services;
    }

    private static Task SetStatus(HttpResponse response, int status)
    {
        response.StatusCode = status;
        return Task.CompletedTask;
    }

    /// <summary>Ends sessions of disabled users and after a password change, within 30 seconds.</summary>
    private static async Task ValidateSessionAsync(CookieValidatePrincipalContext context)
    {
        var services = context.HttpContext.RequestServices;
        var user = context.Principal!;
        var id = user.GetUserId();
        _ = Guid.TryParse(user.FindFirstValue(Policies.SecurityStampClaim), out var stamp);

        var isValid = await services.GetRequiredService<IMemoryCache>().GetOrCreateAsync($"session:{id}:{stamp}", entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30);
            entry.Size = 1;
            return services.GetRequiredService<IUserService>()
                .IsSessionValidAsync(id, stamp, context.HttpContext.RequestAborted);
        });

        if (!isValid)
            context.RejectPrincipal();
    }
}
