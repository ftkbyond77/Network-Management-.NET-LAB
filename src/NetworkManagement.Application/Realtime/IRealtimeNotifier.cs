namespace NetworkManagement.Application.Realtime;

/// <summary>Tells open dashboards that something changed.</summary>
public interface IRealtimeNotifier
{
    Task SendAsync(string message, object content, CancellationToken cancellationToken);
}

public static class RealtimeMessages
{
    public const string Traffic = "traffic";
    public const string Live = "live";
    public const string Collector = "collector";
    public const string Devices = "devices";
    public const string Anomaly = "anomaly";
    public const string SecurityTest = "securityTest";
}

public record TrafficNotice(
    int CollectorId, string InterfaceName, DateTime TimeUtc,
    double BitsInPerSecond, double BitsOutPerSecond, long Packets);
