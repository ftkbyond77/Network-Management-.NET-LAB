using NetworkManagement.Application.Observability;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;

namespace NetworkManagement.API.Extensions;

public static class MonitoringExtensions
{
    /// <summary>
    /// Sends metrics with the OpenTelemetry protocol, which Prometheus accepts
    /// directly. Without an address nothing is measured or sent.
    /// </summary>
    public static IServiceCollection AddPlatformMonitoring(this IServiceCollection services, IConfiguration configuration)
    {
        var address = configuration["Monitoring:OtlpMetricsEndpoint"];
        if (string.IsNullOrWhiteSpace(address))
            return services;

        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService("network-management-api", autoGenerateServiceInstanceId: false,
                serviceInstanceId: Environment.MachineName))
            .WithMetrics(metrics => metrics
                .AddMeter(PlatformMetrics.MeterName)
                .AddAspNetCoreInstrumentation()
                .AddRuntimeInstrumentation()
                .AddOtlpExporter((exporter, reader) =>
                {
                    exporter.Endpoint = new Uri(address);
                    exporter.Protocol = OtlpExportProtocol.HttpProtobuf;
                    reader.PeriodicExportingMetricReaderOptions.ExportIntervalMilliseconds = 15_000;
                }));

        return services;
    }
}
