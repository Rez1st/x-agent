using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using XAgent.Core.Agents;
using XAgent.Core.Events;
using XAgent.Core.Notifications;
using XAgent.Core.Orchestration;
using XAgent.Core.Posts;
using XAgent.Infrastructure.Options;
using XAgent.Infrastructure.Persistence;

namespace XAgent.Infrastructure.Orchestration;

public sealed partial class AgentDispatcher(
    IServiceScopeFactory scopes,
    TimeProvider time,
    INotifier notifier,
    IOptions<AgentRunOptions> options,
    ILogger<AgentDispatcher> logger)
{
    private const int SqliteConstraintError = 19;

    private static readonly TimeSpan MarkGrace = TimeSpan.FromMinutes(1);

    // The limit counts only steps where an agent actually ran: a disabled or missing agent
    // must not use up the tick and starve the steps behind it.
    public async Task<IReadOnlyList<StepResult>> RunAsync(
        IEnumerable<DueStep> steps,
        int maxSteps,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxSteps, 1);

        var results = new List<StepResult>();
        var runs = 0;
        foreach (var step in steps)
        {
            if (runs == maxSteps)
            {
                break;
            }

            var result = await RunStepAsync(step, cancellationToken);
            results.Add(result);
            if (result.AgentRan)
            {
                runs++;
            }
        }

        return results;
    }

    // Each step gets its own scope and DbContext: the change and its journal record
    // are saved together, or only the journal record of a failed run.
    public async Task<StepResult> RunStepAsync(DueStep step, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(step);
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<XAgentDbContext>();
        return step.PostId is null
            ? await RunScheduledStepAsync(step, scope.ServiceProvider, db, cancellationToken)
            : await RunPostStepAsync(step, step.PostId.Value, scope.ServiceProvider, db, cancellationToken);
    }

    private async Task<StepResult> RunPostStepAsync(
        DueStep step,
        Guid postId,
        IServiceProvider services,
        XAgentDbContext db,
        CancellationToken cancellationToken)
    {
        var definition = await db.Agents.AsNoTracking()
            .Where(agent => agent.Kind == step.Agent && agent.IsEnabled)
            .OrderBy(agent => agent.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (definition is null)
        {
            return new StepResult(step, StepOutcome.NoEnabledAgent);
        }

        var agent = services.GetServices<IPostAgent>().FirstOrDefault(candidate => candidate.Kind == step.Agent);
        if (agent is null)
        {
            return new StepResult(step, StepOutcome.NotImplemented);
        }

        var post = await db.Posts.SingleOrDefaultAsync(candidate => candidate.Id == postId, cancellationToken);
        if (post is null)
        {
            return new StepResult(step, StepOutcome.Stale);
        }

        var next = PostNextStep.For(post);
        if (next.Agent != step.Agent || !next.IsDueForAgent(time.GetUtcNow()))
        {
            return new StepResult(step, StepOutcome.Stale);
        }

        var mark = await TryMarkRunningAsync(db, definition, post.Id, cancellationToken);
        if (mark is null)
        {
            return new StepResult(step, StepOutcome.Stale);
        }

        try
        {
            return await RunMarkedPostStepAsync(step, definition, agent, post, db, cancellationToken);
        }
        finally
        {
            await ClearRunningAsync(db, definition, mark);
        }
    }

    private async Task<StepResult> RunMarkedPostStepAsync(
        DueStep step,
        AgentDefinition definition,
        IPostAgent agent,
        Post post,
        XAgentDbContext db,
        CancellationToken cancellationToken)
    {
        var before = post.Status;
        using var run = StartRun(cancellationToken);
        try
        {
            await agent.RunAsync(definition, post, run.Token);
            if (post.Status == before)
            {
                LogNoProgress(logger, definition.Name, post.Id, before);
                await JournalOnlyAsync(db, AgentEvent.Record(definition, StepOutcome.NoProgress, time, post.Id, before), cancellationToken);
                return new StepResult(step, StepOutcome.NoProgress);
            }

            var record = AgentEvent.Record(definition, StepOutcome.Done, time, post.Id, before, post.Status);
            db.AgentEvents.Add(record);

            // The agent's work is done (and paid for); a shutdown starting now must not throw it away.
            await db.SaveChangesAsync(CancellationToken.None);
            LogDone(logger, definition.Name, post.Id, before, post.Status);
            await NotifyAsync(record, previousOutcome: null, cancellationToken);
            return new StepResult(step, StepOutcome.Done);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone else (another Worker, the marketer) moved the post first; their change wins.
            LogConflict(logger, definition.Name, post.Id);
            return new StepResult(step, StepOutcome.Stale);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            var error = FailureText(exception, run);
            LogFailed(logger, definition.Name, error, exception);
            await JournalOnlyAsync(db, AgentEvent.Record(definition, StepOutcome.Failed, time, post.Id, before, detail: error), cancellationToken);
            return new StepResult(step, StepOutcome.Failed, error);
        }
    }

    private async Task<StepResult> RunScheduledStepAsync(
        DueStep step,
        IServiceProvider services,
        XAgentDbContext db,
        CancellationToken cancellationToken)
    {
        var definition = await db.Agents.AsNoTracking()
            .SingleOrDefaultAsync(agent => agent.Id == step.AgentId && agent.Kind == step.Agent && agent.IsEnabled, cancellationToken);
        if (definition is null)
        {
            return new StepResult(step, StepOutcome.NoEnabledAgent);
        }

        var agent = services.GetServices<IScheduledAgent>().FirstOrDefault(candidate => candidate.Kind == step.Agent);
        if (agent is null)
        {
            return new StepResult(step, StepOutcome.NotImplemented);
        }

        var lastRun = await db.LastRunAsync(definition.Id, cancellationToken);
        if (!AgentSchedule.IsDue(definition.RunEvery, lastRun, time.GetUtcNow()))
        {
            return new StepResult(step, StepOutcome.Stale);
        }

        var mark = await TryMarkRunningAsync(db, definition, postId: null, cancellationToken);
        if (mark is null)
        {
            return new StepResult(step, StepOutcome.Stale);
        }

        try
        {
            return await RunMarkedScheduledStepAsync(step, definition, agent, db, cancellationToken);
        }
        finally
        {
            await ClearRunningAsync(db, definition, mark);
        }
    }

    private async Task<StepResult> RunMarkedScheduledStepAsync(
        DueStep step,
        AgentDefinition definition,
        IScheduledAgent agent,
        XAgentDbContext db,
        CancellationToken cancellationToken)
    {
        using var run = StartRun(cancellationToken);
        try
        {
            var ideas = await agent.RunAsync(definition, run.Token);
            if (ideas.Any(idea => idea.Status != PostStatus.Idea))
            {
                throw new InvalidOperationException($"{definition.Name} returned posts that are not new ideas.");
            }

            var detail = ideas.Count == 1 ? "1 idea" : $"{ideas.Count} ideas";
            db.Posts.AddRange(ideas);
            var record = AgentEvent.Record(definition, StepOutcome.Done, time, detail: detail);
            db.AgentEvents.Add(record);
            await db.SaveChangesAsync(CancellationToken.None);
            LogScheduledDone(logger, definition.Name, detail);
            await NotifyAsync(record, previousOutcome: null, cancellationToken);
            return new StepResult(step, StepOutcome.Done);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            var error = FailureText(exception, run);
            LogFailed(logger, definition.Name, error, exception);
            await JournalOnlyAsync(db, AgentEvent.Record(definition, StepOutcome.Failed, time, detail: error), cancellationToken);
            return new StepResult(step, StepOutcome.Failed, error);
        }
    }

    // Cancelled on shutdown or when the step runs longer than Orchestrator:StepTimeout.
    private CancellationTokenSource StartRun(CancellationToken cancellationToken)
    {
        var run = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        run.CancelAfter(options.Value.StepTimeout);
        return run;
    }

    private string FailureText(Exception exception, CancellationTokenSource run) =>
        exception is OperationCanceledException && run.IsCancellationRequested
            ? $"Timed out after {options.Value.StepTimeout}"
            : exception.Message;

    // Saved on its own before the run, so the Api can show the agent as working while it runs.
    // The mark outlives the step timeout a little; an older one was left by a crashed or hung run and is replaced.
    private async Task<AgentActivity?> TryMarkRunningAsync(XAgentDbContext db, AgentDefinition definition, Guid? postId, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var expired = await db.AgentActivities
            .Where(activity => activity.AgentId == definition.Id && activity.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken);
        if (expired > 0)
        {
            LogExpiredMark(logger, definition.Name);
        }

        var mark = AgentActivity.Start(definition, postId, options.Value.StepTimeout + MarkGrace, time);
        db.AgentActivities.Add(mark);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return mark;
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqliteException { SqliteErrorCode: SqliteConstraintError })
        {
            db.Entry(mark).State = EntityState.Detached;
            LogBusy(logger, definition.Name);
            return null;
        }
    }

    // Removes only this run's mark, whatever the outcome, even on shutdown.
    private async Task ClearRunningAsync(XAgentDbContext db, AgentDefinition definition, AgentActivity mark)
    {
        try
        {
            await db.AgentActivities
                .Where(activity => activity.AgentId == definition.Id && activity.RunId == mark.RunId)
                .ExecuteDeleteAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            LogClearFailed(logger, definition.Name, exception);
        }
    }

    // Drops whatever the agent changed, keeps only the record that the run happened,
    // and notifies only once that record is saved.
    private async Task JournalOnlyAsync(XAgentDbContext db, AgentEvent record, CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();
        StepOutcome? previousOutcome;
        try
        {
            previousOutcome = record.Outcome == StepOutcome.Failed
                ? await db.LastOutcomeAsync(record.AgentId, record.PostId, cancellationToken)
                : null;
            db.AgentEvents.Add(record);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            LogJournalFailed(logger, record.AgentName, exception);
            return;
        }

        await NotifyAsync(record, previousOutcome, cancellationToken);
    }

    // A broken channel must not undo a saved step: the failure goes to the log.
    private async Task NotifyAsync(AgentEvent record, StepOutcome? previousOutcome, CancellationToken cancellationToken)
    {
        var notification = NotificationRules.For(record, previousOutcome);
        if (notification is null)
        {
            return;
        }

        try
        {
            await notifier.NotifyAsync(notification, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            LogNotifyFailed(logger, notification.Recipient, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{Agent} moved post {PostId} from {From} to {To}")]
    private static partial void LogDone(ILogger logger, string agent, Guid postId, PostStatus from, PostStatus to);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Agent} finished: {Detail}")]
    private static partial void LogScheduledDone(ILogger logger, string agent, string detail);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Agent} finished without moving post {PostId} from {Status}; nothing saved")]
    private static partial void LogNoProgress(ILogger logger, string agent, Guid postId, PostStatus status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Agent} lost the race for post {PostId}: it changed meanwhile, nothing saved")]
    private static partial void LogConflict(ILogger logger, string agent, Guid postId);

    [LoggerMessage(Level = LogLevel.Error, Message = "{Agent} failed ({Error}); its changes were dropped")]
    private static partial void LogFailed(ILogger logger, string agent, string error, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not journal the run of {Agent}")]
    private static partial void LogJournalFailed(ILogger logger, string agent, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Agent} is already running elsewhere; step skipped")]
    private static partial void LogBusy(ILogger logger, string agent);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Replaced an expired running mark of {Agent}: an earlier run crashed or hung")]
    private static partial void LogExpiredMark(ILogger logger, string agent);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not clear the running mark of {Agent}; it expires on its own")]
    private static partial void LogClearFailed(ILogger logger, string agent, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not notify {Recipient}")]
    private static partial void LogNotifyFailed(ILogger logger, Recipient recipient, Exception exception);
}
