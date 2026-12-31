using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Options;
using NetworkManagement.Application.Collection;
using NetworkManagement.Infrastructure.NetworkCollectors.PacketCapture;
using NetworkManagement.Infrastructure.NetworkCollectors.Processes;
using NetworkManagement.Worker;
using NetworkManagement.Worker.Workers;
using Serilog;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

builder.Services.AddWindowsService(service => service.ServiceName = "NetworkManagementCollector");
builder.Services.AddSerilog(logging => logging
    .ReadFrom.Configuration(builder.Configuration)
    .WriteTo.Console());

builder.Services.AddSingleton<IValidateOptions<CollectorOptions>, CollectorOptionsValidator>();
builder.Services.AddOptions<CollectorOptions>()
    .BindConfiguration(CollectorOptions.SectionName)
    .ValidateOnStart();

builder.Services.AddSingleton<CollectorState>();
builder.Services.AddSingleton<IPacketSource, PcapPacketSource>();
builder.Services.AddSingleton<IProcessLookup>(
    OperatingSystem.IsWindows() ? new WindowsProcessLookup() : new NoProcessLookup());

builder.Services.AddHttpClient<PlatformApiClient>((provider, http) =>
{
    var options = provider.GetRequiredService<IOptions<CollectorOptions>>().Value;
    http.BaseAddress = new Uri(options.ApiBaseUrl.TrimEnd('/') + "/");
    http.DefaultRequestHeaders.Add("X-Collector-Key", options.ApiKey);
    http.Timeout = TimeSpan.FromSeconds(20);
}).ConfigurePrimaryHttpMessageHandler(provider =>
{
    var handler = new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(10) };
    var file = provider.GetRequiredService<IOptions<CollectorOptions>>().Value.TrustedCertificate;

    if (file.Length > 0)
    {
        // The certificate replaces the usual checks, because it is known in advance.
        using var trusted = X509CertificateLoader.LoadCertificateFromFile(file);
        var expected = trusted.RawData;
        handler.SslOptions.RemoteCertificateValidationCallback = (_, certificate, _, _) =>
            certificate is not null && certificate.GetRawCertData().AsSpan().SequenceEqual(expected);
    }

    return handler;
});

builder.Services.AddHostedService<HeartbeatWorker>();
builder.Services.AddHostedService<CaptureWorker>();
builder.Services.AddHostedService<BatchSender>();
builder.Services.AddHostedService<LiveSender>();

try
{
    await builder.Build().RunAsync();
    return 0;
}
catch (OptionsValidationException ex)
{
    foreach (var failure in ex.Failures)
        Console.Error.WriteLine($"Invalid configuration: {failure}");

    return 1;
}
