namespace NetworkManagement.Worker.Workers;

/// <summary>Sends the last second to open dashboards. A lost one is not sent again: the next is already there.</summary>
public class LiveSender(PlatformApiClient api, CollectorState state, ILogger<LiveSender> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var sample in state.Live.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await api.SendLiveAsync(sample, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // The other workers already warn when the API is away.
                logger.LogDebug("Live sample not sent: {Reason}", ex.Message);
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
        }
    }
}
