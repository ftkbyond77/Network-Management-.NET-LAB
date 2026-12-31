using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NetworkManagement.API.Security;
using NetworkManagement.Application.Collectors;
using NetworkManagement.Application.Contracts;
using NetworkManagement.Application.Observability;
using NetworkManagement.Application.Realtime;
using NetworkManagement.Application.Traffic;

namespace NetworkManagement.API.Controllers;

/// <summary>For collectors only. They sign in with a key, not as a user.</summary>
[Route("api/v1/ingest")]
[Authorize(Policy = Policies.Collector)]
public class IngestController(
    ICollectorService collectors, ITrafficStore store, IRealtimeNotifier notifier, PlatformMetrics metrics, LiveTraffic live) : PlatformController
{
    [HttpPost("heartbeat")]
    [RequestSizeLimit(1_000_000)]
    public async Task<CollectorInstruction> Heartbeat(CollectorHeartbeat heartbeat, CancellationToken cancellationToken)
    {
        await ValidateAsync(heartbeat, cancellationToken);
        return await collectors.HandleHeartbeatAsync(heartbeat, cancellationToken);
    }

    [HttpPost("traffic")]
    [RequestSizeLimit(4_000_000)]
    public async Task<IActionResult> Traffic(TrafficBatch batch, CancellationToken cancellationToken)
    {
        await ValidateAsync(batch, cancellationToken);
        var saved = await store.SaveAsync(batch, cancellationToken);

        if (saved is null)
            return Ok();

        metrics.BatchSaved(batch);
        await notifier.SendAsync(RealtimeMessages.Traffic, new TrafficNotice(
            saved.CollectorId, saved.InterfaceName, saved.TimeUtc,
            BandwidthCalculator.BitsPerSecond(saved.BytesIn, saved.DurationMs),
            BandwidthCalculator.BitsPerSecond(saved.BytesOut, saved.DurationMs),
            saved.PacketsIn + saved.PacketsOut), cancellationToken);

        return Accepted();
    }

    /// <summary>One second of traffic. It goes to open dashboards only and is not stored.</summary>
    [HttpPost("live")]
    [RequestSizeLimit(200_000)]
    public async Task<IActionResult> Live(LiveSample sample, CancellationToken cancellationToken)
    {
        await ValidateAsync(sample, cancellationToken);
        if (await collectors.FindIdAsync(sample.CollectorName, cancellationToken) is not { } id)
            return Conflict();

        await notifier.SendAsync(RealtimeMessages.Live, live.Add(id, sample), cancellationToken);
        return Accepted();
    }
}
