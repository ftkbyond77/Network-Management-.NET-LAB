using NetworkManagement.Infrastructure.SecurityTesting;

namespace NetworkManagement.API.BackgroundServices;

/// <summary>Runs tests one at a time, so they do not disturb each other's measurements.</summary>
public class SecurityTestWorker(
    IServiceScopeFactory scopes, SecurityTestQueue queue, ILogger<SecurityTestWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using (var scope = scopes.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<SecurityTestRunner>().CloseInterruptedAsync(stoppingToken);

        await foreach (var id in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<SecurityTestRunner>()
                    .RunAsync(id, queue.GetToken(id), stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Could not run security test {Id}", id);
            }
            finally
            {
                queue.Remove(id);
            }
        }
    }
}
