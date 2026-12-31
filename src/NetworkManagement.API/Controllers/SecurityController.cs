using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NetworkManagement.API.Extensions;
using NetworkManagement.API.Security;
using NetworkManagement.Application.SecurityTesting;
using NetworkManagement.Application.Traffic;
using NetworkManagement.Domain.Entities;

namespace NetworkManagement.API.Controllers;

[Route("api/v1/security")]
public class SecurityController(ISecurityTestService tests, ISecurityTargetService targets) : PlatformController
{
    [HttpGet("targets")]
    public Task<List<TargetView>> Targets(CancellationToken cancellationToken) => targets.GetAllAsync(cancellationToken);

    [HttpPost("targets")]
    [Authorize(Policy = Policies.Operator)]
    [EnableRateLimiting(RateLimits.SecurityTests)]
    public async Task<ActionResult<TargetView>> AddTarget(CreateTargetRequest request, CancellationToken cancellationToken)
    {
        await ValidateAsync(request, cancellationToken);
        var target = await targets.CreateAsync(request, User.GetName(), User.IsInRole(nameof(Domain.Enums.UserRole.Admin)), cancellationToken);
        await AuditAsync("AddTarget", $"{target.Name}: {target.Host} ({target.Scope}), permission confirmed: {request.HasPermission}", cancellationToken);
        return Created($"api/v1/security/targets/{target.Id}", target);
    }

    [HttpPost("targets/{id:int}/verify")]
    [Authorize(Policy = Policies.Operator)]
    [EnableRateLimiting(RateLimits.SecurityTests)]
    public async Task<TargetView> VerifyTarget(int id, VerifyTargetRequest request, CancellationToken cancellationToken)
    {
        var target = await targets.VerifyAsync(id, request.Method, cancellationToken);
        await AuditAsync("VerifyTarget", $"{target.Name}: {target.Host} by {request.Method}", cancellationToken);
        return target;
    }

    [HttpDelete("targets/{id:int}")]
    [Authorize(Policy = Policies.Operator)]
    public async Task<IActionResult> DeleteTarget(int id, CancellationToken cancellationToken)
    {
        await AuditAsync("DeleteTarget", await targets.DeleteAsync(id, cancellationToken), cancellationToken);
        return NoContent();
    }

    [HttpGet("scans")]
    public Task<PagedResult<SecurityTest>> GetAll([FromQuery] PageQuery page, CancellationToken cancellationToken) =>
        tests.GetAsync(page.ToRequest(), cancellationToken);

    [HttpGet("scans/{id:int}")]
    public Task<SecurityTest> GetById(int id, CancellationToken cancellationToken) =>
        tests.GetByIdAsync(id, cancellationToken);

    [HttpPost("scans")]
    [Authorize(Policy = Policies.Operator)]
    [EnableRateLimiting(RateLimits.SecurityTests)]
    public async Task<ActionResult<SecurityTest>> Start(StartTestRequest request, CancellationToken cancellationToken)
    {
        await ValidateAsync(request, cancellationToken);
        var test = await tests.StartAsync(request, User.GetName(), cancellationToken);
        await AuditAsync("StartTest", $"{test.Type} on {test.TargetName}, test {test.Id}", cancellationToken);
        return Accepted($"api/v1/security/scans/{test.Id}", test);
    }

    [HttpPost("scans/{id:int}/cancel")]
    [Authorize(Policy = Policies.Operator)]
    public async Task<IActionResult> Cancel(int id, CancellationToken cancellationToken)
    {
        await tests.CancelAsync(id, cancellationToken);
        await AuditAsync("CancelTest", $"Test {id}", cancellationToken);
        return Accepted();
    }

    [HttpGet("scans/{id:int}/report")]
    public async Task<IActionResult> Report(int id, CancellationToken cancellationToken)
    {
        var test = await tests.GetByIdAsync(id, cancellationToken);
        var csv = new StringBuilder();
        Row("Test", test.Id.ToString());
        Row("Type", test.Type.ToString());
        Row("Target", test.TargetName);
        Row("Address", test.TargetAddress ?? "");
        Row("Requested by", test.RequestedBy);
        Row("Started (UTC)", test.StartedUtc?.ToString("u") ?? "");
        Row("Finished (UTC)", test.FinishedUtc?.ToString("u") ?? "");
        Row("Status", test.Status.ToString());
        Row("Summary", test.Summary ?? "");
        csv.AppendLine();
        Row("Time (UTC)", "Step", "Success", "Duration (ms)", "Detail", "Meaning");

        foreach (var r in test.Results)
            Row(r.TimeUtc.ToString("u"), r.Step, r.Success ? "yes" : "no",
                r.DurationMs?.ToString("F1", CultureInfo.InvariantCulture) ?? "", r.Detail, r.Advice ?? "");

        // The BOM makes Excel read the file as UTF-8.
        return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray(),
            "text/csv", $"test-{test.Id}-{test.Type}.csv");

        void Row(params string[] cells) => csv.AppendJoin(',', cells.Select(Escape)).AppendLine();
    }

    /// <summary>Text starting with = + - or @ would run as a formula in a spreadsheet.</summary>
    private static string Escape(string cell)
    {
        if (cell.Length > 0 && "=+-@\t\r".Contains(cell[0]))
            cell = "'" + cell;

        return $"\"{cell.Replace("\"", "\"\"")}\"";
    }
}

public record DashboardSummary(
    TrafficOverview Traffic, IReadOnlyList<BandwidthNow> Bandwidth, int OpenConnections, int OpenAnomalies,
    int CollectorsRunning, int CollectorsTotal, int DevicesOnline, int DevicesTotal);

[Route("api/v1/dashboard")]
public class DashboardController : PlatformController
{
    [HttpGet("summary")]
    public Task<DashboardSummary> Summary(
        [FromQuery] TrafficQuery query,
        [FromServices] ITrafficQueries traffic,
        [FromServices] Application.Anomalies.IAnomalyService anomalies,
        [FromServices] Application.Collectors.ICollectorService collectors,
        [FromServices] Application.Interfaces.IDeviceRepository devices,
        CancellationToken cancellationToken) => CachedAsync(async () =>
    {
        // One after another: a DbContext cannot run two queries at once.
        var allCollectors = await collectors.GetAllAsync(cancellationToken);
        var allDevices = await devices.GetAllAsync(cancellationToken);

        return new DashboardSummary(
            await traffic.GetOverviewAsync(query.ToFilter(), cancellationToken),
            await traffic.GetCurrentBandwidthAsync(cancellationToken),
            await traffic.CountOpenConnectionsAsync(cancellationToken),
            await anomalies.CountOpenAsync(cancellationToken),
            allCollectors.Count(c => c.IsRunning),
            allCollectors.Count,
            allDevices.Count(d => d.Status == Domain.Enums.DeviceStatus.Online),
            allDevices.Count);
    });
}

[Route("api/v1/statistics")]
public class StatisticsController(ITrafficQueries queries) : PlatformController
{
    [HttpGet("interfaces")]
    public Task<List<InterfaceUsage>> Interfaces([FromQuery] TrafficQuery query, CancellationToken cancellationToken) =>
        CachedAsync(() => queries.GetInterfacesAsync(query.ToFilter(), cancellationToken));
}
