using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using NetworkManagement.API.Security;
using NetworkManagement.Application.Auditing;

namespace NetworkManagement.API.Controllers;

[ApiController]
[Authorize]
public abstract class PlatformController : ControllerBase
{
    private static readonly TimeSpan CacheTime = TimeSpan.FromSeconds(1.5);

    protected async Task ValidateAsync<T>(T request, CancellationToken cancellationToken) =>
        await HttpContext.RequestServices.GetRequiredService<IValidator<T>>()
            .ValidateAndThrowAsync(request, cancellationToken);

    protected Task AuditAsync(string action, string detail, CancellationToken cancellationToken, bool success = true) =>
        HttpContext.RequestServices.GetRequiredService<IAuditTrail>().WriteAsync(
            User.GetName(), action, detail, HttpContext.Connection.RemoteIpAddress?.ToString(), success, cancellationToken);

    /// <summary>
    /// Several open dashboards ask the same question every few seconds. They
    /// share one answer. Only for data that is the same for every user.
    /// </summary>
    protected async Task<T> CachedAsync<T>(Func<Task<T>> load)
    {
        var cache = HttpContext.RequestServices.GetRequiredService<IMemoryCache>();
        var key = $"{Request.Path}{Request.QueryString}";

        return (await cache.GetOrCreateAsync(key, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheTime;
            entry.Size = 1;
            return load();
        }))!;
    }
}
