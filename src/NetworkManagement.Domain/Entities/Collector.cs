namespace NetworkManagement.Domain.Entities;

public class Collector
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string MachineName { get; set; } = string.Empty;
    public DateTime LastSeenUtc { get; set; }
    public bool IsRunning { get; set; }
    public string? RunningInterface { get; set; }
    public string? LastError { get; set; }
    public long PacketsDropped { get; set; }

    /// <summary>What the operator asked for. The collector follows at its next heartbeat.</summary>
    public bool ShouldRun { get; set; }
    public string? WantedInterface { get; set; }
    public string? Filter { get; set; }

    public List<CollectorInterface> Interfaces { get; set; } = [];
}

public class CollectorInterface
{
    public int Id { get; set; }
    public int CollectorId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Addresses { get; set; } = string.Empty;
    public bool IsUp { get; set; }
}
