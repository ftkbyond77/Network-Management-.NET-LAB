namespace NetworkManagement.Worker.Workers;

/// <summary>Delivers batches in order. A failed batch is sent again; the API ignores duplicates.</summary>
public class BatchSender(PlatformApiClient api, CollectorState state, ILogger<BatchSender> logger) : BackgroundService
{
    private static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var batch in state.Pending.Reader.ReadAllAsync(stoppingToken))
        {
            var delay = TimeSpan.FromSeconds(1);

            while (true)
            {
                try
                {
                    if (!await api.SendBatchAsync(batch, stoppingToken))
                        logger.LogError("The API rejected batch {BatchId}; it was discarded", batch.BatchId);

                    break;
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning("Sending failed, next try in {Delay}: {Reason}", delay, ex.Message);
                    await Task.Delay(delay, stoppingToken);
                    delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, MaxDelay.Ticks));
                }
            }
        }
    }
}
