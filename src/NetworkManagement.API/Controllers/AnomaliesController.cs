using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NetworkManagement.API.Security;
using NetworkManagement.Application.Anomalies;
using NetworkManagement.Application.Traffic;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.API.Controllers;

[Route("api/v1/anomalies")]
public class AnomaliesController(IAnomalyService anomalies) : PlatformController
{
    [HttpGet]
    public Task<PagedResult<AnomalyEvent>> Get(
        [FromQuery] PageQuery page, AnomalySeverity? severity, AnomalyType? type, int? collectorId, bool onlyOpen = false,
        [Range(1, 365)] int days = 30, CancellationToken cancellationToken = default) =>
        anomalies.GetAsync(
            new AnomalyFilter(DateTime.UtcNow.AddDays(-days), severity, type, onlyOpen, collectorId), page.ToRequest(), cancellationToken);

    [HttpGet("{id:long}")]
    public Task<AnomalyEvent> GetById(long id, CancellationToken cancellationToken) =>
        anomalies.GetByIdAsync(id, cancellationToken);

    [HttpPost("{id:long}/acknowledge")]
    [Authorize(Policy = Policies.Operator)]
    public async Task<AnomalyEvent> Acknowledge(long id, CancellationToken cancellationToken)
    {
        var anomaly = await anomalies.AcknowledgeAsync(id, User.GetName(), cancellationToken);
        await AuditAsync("AcknowledgeAnomaly", $"{anomaly.Type} {id}", cancellationToken);
        return anomaly;
    }
}
