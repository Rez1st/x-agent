using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using XAgent.Core.Orchestration;
using XAgent.Infrastructure.Orchestration;
using XAgent.Infrastructure.Persistence;

namespace XAgent.Worker;

public sealed partial class OrchestratorLoop(
    IServiceScopeFactory scopes,
    AgentDispatcher dispatcher,
    IOptions<OrchestratorOptions> options,
    TimeProvider time,
    ILogger<OrchestratorLoop> logger) : BackgroundService
{
    private string? _lastSummary;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = options.Value.TickInterval;
        LogStarted(logger, interval);
        using var timer = new PeriodicTimer(interval, time);
        try
        {
            await ClearLeftoverActivitiesAsync(stoppingToken);
            do
            {
                await TickSafelyAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    // Marks of runs interrupted by a crash or kill; nothing runs yet, so every mark is stale.
    private async Task ClearLeftoverActivitiesAsync(CancellationToken stoppingToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<XAgentDbContext>();
        var cleared = await db.AgentActivities.ExecuteDeleteAsync(stoppingToken);
        if (cleared > 0)
        {
            LogLeftoverActivities(logger, cleared);
        }
    }

    private async Task TickSafelyAsync(CancellationToken stoppingToken)
    {
        try
        {
            await TickAsync(stoppingToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
        {
            LogTickFailed(logger, exception);
        }
    }

    private async Task TickAsync(CancellationToken stoppingToken)
    {
        TickPlan plan;
        IReadOnlyList<DueStep> scheduled;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<XAgentDbContext>();
            var now = time.GetUtcNow();
            var retries = new RetryPolicy(options.Value.RetryBaseDelay, options.Value.RetryMaxDelay);
            var posts = await db.ActivePosts().ToListAsync(stoppingToken);
            var built = TickPlan.Build(posts, now);
            var histories = await db.RunHistoriesAsync(built.Due.Select(step => step.PostId!.Value).ToList(), stoppingToken);
            plan = built.WithRetries(histories, retries, now);
            scheduled = await db.DueScheduledStepsAsync(now, retries, stoppingToken);
        }

        // Post steps go first: finishing posts matters more than finding new ideas.
        var results = await dispatcher.RunAsync(plan.Due.Concat(scheduled), options.Value.MaxStepsPerTick, stoppingToken);

        // Log only changes, so a waiting queue does not repeat every minute.
        var summary = $"{plan.Describe()}; scheduled due: {scheduled.Count} | run: {StepResult.Describe(results)}";
        if (summary == _lastSummary)
        {
            LogUnchanged(logger, summary);
            return;
        }

        _lastSummary = summary;
        if (plan.Broken.Count > 0)
        {
            LogBroken(logger, string.Join(", ", plan.Broken));
        }

        if (plan.IsIdle && scheduled.Count == 0)
        {
            LogIdle(logger);
        }
        else
        {
            LogPlan(logger, summary);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Orchestrator started, tick every {Interval}")]
    private static partial void LogStarted(ILogger logger, TimeSpan interval);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Orchestrator: cleared {Count} running marks left by a previous run")]
    private static partial void LogLeftoverActivities(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Orchestrator: {Summary}")]
    private static partial void LogPlan(ILogger logger, string summary);

    [LoggerMessage(Level = LogLevel.Information, Message = "Orchestrator: nothing to do")]
    private static partial void LogIdle(ILogger logger);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Orchestrator: unchanged, {Summary}")]
    private static partial void LogUnchanged(ILogger logger, string summary);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Orchestrator: posts skipped as inconsistent, check them by hand: {PostIds}")]
    private static partial void LogBroken(ILogger logger, string postIds);

    [LoggerMessage(Level = LogLevel.Error, Message = "Orchestrator tick failed; next tick will retry")]
    private static partial void LogTickFailed(ILogger logger, Exception exception);
}
