using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NetworkManagement.Application.Users;
using NetworkManagement.Infrastructure.Persistence;

namespace NetworkManagement.API.Extensions;

public static class DatabaseStartup
{
    public static async Task PrepareDatabaseAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var stopping = app.Lifetime.ApplicationStopping;

        // Turn this off and run "dotnet ef database update" from the pipeline
        // when several copies of the API start at the same time.
        if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
        {
            // Changing a large table can take longer than the usual 30 seconds.
            var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>().Database;
            database.SetCommandTimeout(TimeSpan.FromMinutes(5));
            await database.MigrateAsync(stopping);
            database.SetCommandTimeout(null);
        }

        var settings = scope.ServiceProvider.GetRequiredService<IOptions<PlatformAuthenticationOptions>>().Value;
        var users = scope.ServiceProvider.GetRequiredService<IUserService>();

        if (settings.InitialAdminPassword.Length > 0)
        {
            if (await users.EnsureInitialAdminAsync(settings.InitialAdminUser, settings.InitialAdminPassword, stopping))
                app.Logger.LogInformation("Created the first administrator: {UserName}", settings.InitialAdminUser);
        }
        else if ((await users.GetAllAsync(stopping)).Count == 0)
        {
            app.Logger.LogWarning(
                "Nobody can sign in: there are no users. Set Authentication:InitialAdminPassword and restart.");
        }
    }
}
