using System.Threading.Channels;
using Microsoft.Extensions.Options;
using NetworkManagement.Application.Collection;
using NetworkManagement.Application.Contracts;

namespace NetworkManagement.Worker;

/// <summary>What the workers share: the operator's instruction, the status, and unsent batches.</summary>
public class CollectorState
{
    private volatile CollectorInstruction _instruction = new(false, null, null);
    private volatile string? _runningInterface;
    private volatile string? _lastError;

    public CollectorState(IOptions<CollectorOptions> options, ILogger<CollectorState> logger)
    {
        Pending = Channel.CreateBounded<TrafficBatch>(
            new BoundedChannelOptions(options.Value.MaxPendingBatches)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true
            },
            batch => logger.LogWarning(
                "Too many unsent batches; discarded the one from {WindowStart}", batch.WindowStartUtc));
    }

    public Channel<TrafficBatch> Pending { get; }

    /// <summary>Only the newest seconds matter; older ones are dropped when the API is slow.</summary>
    public Channel<LiveSample> Live { get; } = Channel.CreateBounded<LiveSample>(
        new BoundedChannelOptions(3) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

    public CaptureCounters Counters { get; } = new();

    public CollectorInstruction Instruction
    {
        get => _instruction;
        set => _instruction = value;
    }

    /// <summary>Null when nothing is being captured.</summary>
    public string? RunningInterface
    {
        get => _runningInterface;
        set => _runningInterface = value;
    }

    public string? LastError
    {
        get => _lastError;
        set => _lastError = value;
    }
}
