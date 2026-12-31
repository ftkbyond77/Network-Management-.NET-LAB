using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using NetworkManagement.API.Security;

namespace NetworkManagement.API.Extensions;

public static class RateLimits
{
    public const string Login = "login";
    public const string SecurityTests = "security-tests";

    public static IServiceCollection AddPlatformRateLimits(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // One user or address cannot use up the server for everyone else.
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                PerMinute(context.User.Identity?.Name ?? Address(context), 1200));
            options.AddPolicy(Login, context => PerMinute(
                Address(context),
                context.RequestServices.GetRequiredService<IConfiguration>().GetValue("RateLimits:LoginsPerMinute", 10)));
            options.AddPolicy(SecurityTests, context => PerMinute(context.User.GetName(), 10));
        });

    private static RateLimitPartition<string> PerMinute(string key, int limit) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limit,
            Window = TimeSpan.FromMinutes(1)
        });

    private static string Address(HttpContext context) => context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
