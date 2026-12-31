using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NetworkManagement.API.Security;
using NetworkManagement.Application.Collectors;
using NetworkManagement.Application.Realtime;

namespace NetworkManagement.API.Controllers;

public record InterfaceRow(int CollectorId, string CollectorName, string Name, string Description,
    IReadOnlyList<string> Addresses, bool IsUp, bool IsCapturing);

[Route("api/v1/network")]
public class NetworkController(ICollectorService collectors, IRealtimeNotifier notifier) : PlatformController
{
    [HttpGet("collectors")]
    public Task<List<CollectorView>> GetCollectors(CancellationToken cancellationToken) =>
        collectors.GetAllAsync(cancellationToken);

    [HttpGet("interfaces")]
    public async Task<IEnumerable<InterfaceRow>> GetInterfaces(CancellationToken cancellationToken) =>
        (await collectors.GetAllAsync(cancellationToken)).SelectMany(c => c.Interfaces.Select(i =>
            new InterfaceRow(c.Id, c.Name, i.Name, i.Description, i.Addresses, i.IsUp && c.IsOnline,
                c.IsRunning && c.RunningInterface == i.Name)));

    /// <summary>The collector follows at its next heartbeat, a few seconds later.</summary>
    [HttpPost("collectors/{id:int}/start")]
    [Authorize(Policy = Policies.Operator)]
    public async Task<ActionResult<CollectorView>> Start(
        int id, StartCollectorRequest request, CancellationToken cancellationToken)
    {
        await ValidateAsync(request, cancellationToken);
        var collector = await collectors.StartAsync(id, request, cancellationToken);
        await AuditAsync("StartCapture", $"{collector.Name} on {request.InterfaceName}, filter: {request.Filter ?? "none"}", cancellationToken);
        await notifier.SendAsync(RealtimeMessages.Collector, collector, cancellationToken);
        return Accepted(collector);
    }

    [HttpPost("collectors/{id:int}/stop")]
    [Authorize(Policy = Policies.Operator)]
    public async Task<ActionResult<CollectorView>> Stop(int id, CancellationToken cancellationToken)
    {
        var collector = await collectors.StopAsync(id, cancellationToken);
        await AuditAsync("StopCapture", collector.Name, cancellationToken);
        await notifier.SendAsync(RealtimeMessages.Collector, collector, cancellationToken);
        return Accepted(collector);
    }
}
