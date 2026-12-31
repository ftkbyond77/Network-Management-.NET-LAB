using System.Diagnostics;
using System.Net;
using System.Threading.Channels;
using Microsoft.Extensions.Options;
using NetworkManagement.Application.Collection;

namespace NetworkManagement.Worker.Workers;

/// <summary>Starts and stops capture to match the instruction, and turns packets into batches.</summary>
public class CaptureWorker(
    IPacketSource source,
    IProcessLookup processes,
    CollectorState state,
    IOptions<CollectorOptions> options,
    ILogger<CaptureWorker> logger) : BackgroundService
{
    // Reading in short bursts wakes the thread 20 times a second instead of
    // once per packet.
    private static readonly TimeSpan ReadPause = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var wanted = GetWantedSettings();

            if (wanted is null)
            {
                await Task.Delay(500, stoppingToken);
                continue;
            }

            try
            {
                await CaptureUntilChangedAsync(wanted, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Capture failed on {Interface}", wanted.InterfaceName);
                state.LastError = ex.Message;
                state.RunningInterface = null;

                // Wait before trying again, but react at once to a new instruction.
                var retryAt = Stopwatch.StartNew();
                while (retryAt.Elapsed < RetryDelay && GetWantedSettings() == wanted)
                    await Task.Delay(500, stoppingToken);
            }
        }
    }

    private CaptureSettings? GetWantedSettings() =>
        state.Instruction is { ShouldRun: true, InterfaceName: { } name } instruction
            ? new CaptureSettings(name, instruction.Filter, options.Value.Promiscuous)
            : null;

    private async Task CaptureUntilChangedAsync(CaptureSettings settings, CancellationToken stoppingToken)
    {
        using var session = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);

        var packets = Channel.CreateBounded<CapturedPacket>(new BoundedChannelOptions(options.Value.ChannelCapacity)
        {
            SingleReader = true,
            SingleWriter = true
        });

        var localAddresses = source.GetInterfaces()
            .Where(i => i.Name == settings.InterfaceName)
            .SelectMany(i => i.Addresses)
            .Select(IPAddress.Parse)
            .ToHashSet();

        // Two windows run side by side: a long one for the database, a short one for the screen.
        var aggregator = new FlowAggregator(options.Value.MaxFlowsPerWindow, processes: processes) { LocalAddresses = localAddresses };
        var live = new LiveWindow(options.Value.Name, settings.InterfaceName, localAddresses, processes);

        // Task.Run because opening an adapter can block for a moment.
        var capture = Task.Run(
            () => source.CaptureAsync(settings, packets.Writer, state.Counters, session.Token), CancellationToken.None);

        logger.LogInformation("Capturing on {Interface}, filter: {Filter}", settings.InterfaceName, settings.Filter);
        state.RunningInterface = settings.InterfaceName;
        state.LastError = null;

        var window = TimeSpan.FromSeconds(options.Value.WindowSeconds);
        var windowStart = DateTime.UtcNow;
        var clock = Stopwatch.StartNew();
        var droppedBefore = state.Counters.Dropped;

        try
        {
            while (GetWantedSettings() == settings && !capture.IsCompleted)
            {
                while (clock.Elapsed < window && !live.IsOver && packets.Reader.TryRead(out var packet))
                {
                    aggregator.Add(packet);
                    live.Add(packet);
                }

                if (live.IsOver)
                {
                    processes.Refresh();
                    state.Live.Writer.TryWrite(live.Take());
                }

                if (clock.Elapsed >= window)
                    CloseWindow();

                await Task.Delay(ReadPause, stoppingToken);
            }

            CloseWindow();
        }
        finally
        {
            await session.CancelAsync();
            state.RunningInterface = null;

            try
            {
                await capture;
            }
            catch (OperationCanceledException)
            {
                logger.LogInformation("Capture stopped on {Interface}", settings.InterfaceName);
            }
        }

        void CloseWindow()
        {
            var dropped = state.Counters.Dropped;
            state.Pending.Writer.TryWrite(aggregator.TakeBatch(
                options.Value.Name, settings.InterfaceName, windowStart, clock.Elapsed, dropped - droppedBefore));

            droppedBefore = dropped;
            windowStart = DateTime.UtcNow;
            clock.Restart();
        }
    }
}
