using System.Net;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using NetworkManagement.API.Extensions;
using NetworkManagement.API.Hubs;
using Serilog;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSerilog((_, logging) =>
{
    logging.ReadFrom.Configuration(builder.Configuration).Enrich.FromLogContext();

    // Readable text for people, JSON for log tools.
    if (builder.Environment.IsDevelopment())
        logging.WriteTo.Console();
    else
        logging.WriteTo.Console(new RenderedCompactJsonFormatter());
});

builder.Services
    .AddPlatformOptions()
    .AddPlatformServices()
    .AddPlatformSecurity()
    .AddPlatformWeb()
    .AddPlatformMonitoring(builder.Configuration);

var app = builder.Build();

try
{
    // Fail with a clear message before touching the database.
    app.Services.GetRequiredService<IStartupValidator>().Validate();
}
catch (OptionsValidationException ex)
{
    foreach (var failure in ex.Failures)
        Console.Error.WriteLine($"Invalid configuration: {failure}");

    return 1;
}

if (app.Configuration.GetValue<bool>("ReverseProxy:Trusted"))
{
    // Only behind our own proxy: otherwise anyone could send a false address.
    var forwarded = new ForwardedHeadersOptions
    {
        ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
    };
    forwarded.KnownIPNetworks.Clear();
    forwarded.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("10.0.0.0/8"));
    forwarded.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("172.16.0.0/12"));
    forwarded.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("192.168.0.0/16"));
    app.UseForwardedHeaders(forwarded);
}

// Outside the exception handler, so it logs the final status code.
app.UseSerilogRequestLogging(options => options.GetLevel = (context, _, error) =>
    error is not null || context.Response.StatusCode >= 500 ? Serilog.Events.LogEventLevel.Error
    : context.Response.StatusCode >= 400 ? Serilog.Events.LogEventLevel.Information
    : Serilog.Events.LogEventLevel.Debug);
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

var origins = app.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
if (origins.Length > 0)
    app.UseCors(cors => cors.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials());

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();
app.MapHub<DashboardHub>("/hubs/dashboard");
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains(ServiceExtensions.ReadyTag)
});

await app.PrepareDatabaseAsync();
await app.RunAsync();
return 0;

/// <summary>Visible to the integration tests.</summary>
public partial class Program;
