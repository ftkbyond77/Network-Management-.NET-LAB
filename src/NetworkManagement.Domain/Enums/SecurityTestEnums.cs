namespace NetworkManagement.Domain.Enums;

public enum SecurityTestType
{
    Ping,
    Latency,
    TcpConnection,
    PortReachability,
    DnsResolution,
    HttpAvailability,
    TlsCertificate,
    SecurityHeaders,
    Throughput,
    TrafficGeneration,
    PacketCapture
}

public enum SecurityTestStatus
{
    Queued,
    Running,
    Passed,
    Failed,
    Cancelled
}

public enum TargetScope
{
    /// <summary>Named in the server settings.</summary>
    BuiltIn,

    /// <summary>A private address. An administrator confirmed the permission to test it.</summary>
    Private,

    /// <summary>A public address. Ownership is proven with a DNS record or a file.</summary>
    Public
}

public enum VerificationMethod
{
    DnsRecord,
    WebFile
}
