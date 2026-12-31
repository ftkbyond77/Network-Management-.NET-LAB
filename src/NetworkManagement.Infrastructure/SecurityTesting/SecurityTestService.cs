using System.Collections.Concurrent;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NetworkManagement.Application.Observability;
using NetworkManagement.Application.Realtime;
using NetworkManagement.Application.SecurityTesting;
using NetworkManagement.Application.Traffic;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Domain.Enums;
using NetworkManagement.Domain.Exceptions;
using NetworkManagement.Infrastructure.Persistence;

namespace NetworkManagement.Infrastructure.SecurityTesting;

/// <summary>Tests waiting to run, and a way to stop them. Shared by requests and the runner.</summary>
public class SecurityTestQueue
{
    private readonly ConcurrentDictionary<int, CancellationTokenSource> _tests = new();
    private readonly Channel<int> _waiting = Channel.CreateBounded<int>(20);

    public bool TryAdd(int id)
    {
        _tests[id] = new CancellationTokenSource();
        if (_waiting.Writer.TryWrite(id)) return true;

        _tests.TryRemove(id, out _);
        return false;
    }

    public IAsyncEnumerable<int> ReadAllAsync(CancellationToken cancellationToken) =>
        _waiting.Reader.ReadAllAsync(cancellationToken);

    public CancellationToken GetToken(int id) =>
        _tests.TryGetValue(id, out var source) ? source.Token : CancellationToken.None;

    public bool Cancel(int id)
    {
        if (!_tests.TryGetValue(id, out var source)) return false;
        source.Cancel();
        return true;
    }

    public void Remove(int id) => _tests.TryRemove(id, out _);
}

public class SecurityTestService(
    PlatformDbContext db, IEnumerable<INetworkTest> tests, SecurityTestQueue queue,
    ISecurityTargetService targets) : ISecurityTestService
{
    public async Task<SecurityTest> StartAsync(
        StartTestRequest request, string userName, CancellationToken cancellationToken)
    {
        var known = await targets.FindAsync(request.TargetName, cancellationToken)
            ?? throw new NotFoundException("This target is not on the list of authorized targets.");
        var target = known.Target;
        var wanted = tests.Single(t => t.Type == request.Type);

        if (!wanted.IsAvailableFor(target))
            throw new ConflictException($"The {request.Type} test is not available for {target.Name}.");
        if (wanted.NeedsPermission && !known.IsVerified)
            throw new ConflictException($"Prove first that {target.Host} belongs to you. The {request.Type} test does more than an ordinary visitor.");

        var test = new SecurityTest
        {
            Type = request.Type,
            TargetName = target.Name,
            Status = SecurityTestStatus.Queued,
            RequestedBy = userName,
            CreatedUtc = DateTime.UtcNow
        };
        db.SecurityTests.Add(test);
        await db.SaveChangesAsync(cancellationToken);

        if (!queue.TryAdd(test.Id))
        {
            db.SecurityTests.Remove(test);
            await db.SaveChangesAsync(cancellationToken);
            throw new ConflictException("Too many tests are waiting. Try again when some have finished.");
        }

        return test;
    }

    public async Task CancelAsync(int id, CancellationToken cancellationToken)
    {
        await GetByIdAsync(id, cancellationToken);
        if (!queue.Cancel(id))
            throw new ConflictException("This test has already finished.");
    }

    public async Task<PagedResult<SecurityTest>> GetAsync(PageRequest page, CancellationToken cancellationToken) =>
        new(
            await db.SecurityTests.AsNoTracking().OrderByDescending(t => t.Id)
                .Skip((page.Page - 1) * page.PageSize).Take(page.PageSize)
                .ToListAsync(cancellationToken),
            page.Page, page.PageSize, await db.SecurityTests.LongCountAsync(cancellationToken));

    public async Task<SecurityTest> GetByIdAsync(int id, CancellationToken cancellationToken) =>
        await db.SecurityTests.AsNoTracking()
            .Include(t => t.Results.OrderBy(r => r.Id))
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
        ?? throw new NotFoundException("Test not found.");
}

/// <summary>Runs one queued test: checks the address, enforces the time limit, stores the outcome.</summary>
public class SecurityTestRunner(
    PlatformDbContext db, IEnumerable<INetworkTest> tests, IRealtimeNotifier notifier, PlatformMetrics metrics,
    ISecurityTargetService targets, IOptions<SecurityTestingOptions> options, ILogger<SecurityTestRunner> logger)
{
    /// <summary>After a restart nothing is running, whatever the database says.</summary>
    public Task<int> CloseInterruptedAsync(CancellationToken cancellationToken) =>
        db.SecurityTests
            .Where(t => t.Status == SecurityTestStatus.Queued || t.Status == SecurityTestStatus.Running)
            .ExecuteUpdateAsync(set => set
                .SetProperty(t => t.Status, SecurityTestStatus.Failed)
                .SetProperty(t => t.FinishedUtc, DateTime.UtcNow)
                .SetProperty(t => t.Summary, "The server restarted during the test."), cancellationToken);

    public async Task RunAsync(int id, CancellationToken cancelRequested, CancellationToken stopping)
    {
        var test = await db.SecurityTests.FirstOrDefaultAsync(t => t.Id == id, stopping);
        if (test is null) return;

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancelRequested, stopping);
        limit.CancelAfter(TimeSpan.FromSeconds(options.Value.MaxSeconds));

        try
        {
            limit.Token.ThrowIfCancellationRequested();
            test.Status = SecurityTestStatus.Running;
            test.StartedUtc = DateTime.UtcNow;

            var target = await targets.FindAsync(test.TargetName, limit.Token)
                ?? throw new TestFailedException("The target was deleted before the test began.");
            var address = await AddressPolicy.ResolveAsync(target, options.Value, limit.Token);
            test.TargetAddress = address.ToString();
            await SaveAndNotifyAsync();

            var context = new TestContext(target.Target, address, options.Value, async result =>
            {
                test.Results.Add(result);
                await SaveAndNotifyAsync();
            });

            test.Summary = await tests.Single(t => t.Type == test.Type).RunAsync(context, limit.Token);
            test.Status = SecurityTestStatus.Passed;
        }
        catch (OperationCanceledException) when (cancelRequested.IsCancellationRequested)
        {
            test.Status = SecurityTestStatus.Cancelled;
            test.Summary = "Cancelled by a user.";
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested)
        {
            test.Status = SecurityTestStatus.Failed;
            test.Summary = stopping.IsCancellationRequested
                ? "The server stopped during the test."
                : $"Stopped after the limit of {options.Value.MaxSeconds} seconds.";
        }
        catch (Exception ex)
        {
            if (ex is not TestFailedException)
                logger.LogWarning(ex, "Security test {Id} failed", id);

            test.Status = SecurityTestStatus.Failed;
            test.Summary = ex.Message.Length <= 500 ? ex.Message : ex.Message[..500];
        }

        test.FinishedUtc = DateTime.UtcNow;
        metrics.TestFinished(test);
        await SaveAndNotifyAsync();

        async Task SaveAndNotifyAsync()
        {
            // Not cancellable: the outcome of a cancelled test must be stored too.
            await db.SaveChangesAsync(CancellationToken.None);
            await notifier.SendAsync(
                RealtimeMessages.SecurityTest, new { test.Id, test.Status }, CancellationToken.None);
        }
    }
}
