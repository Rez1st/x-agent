using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using XAgent.Core.Agents;
using XAgent.Core.Orchestration;
using XAgent.Core.Posts;
using XAgent.Infrastructure.Persistence;

namespace XAgent.Infrastructure.Orchestration;

public sealed partial class AgentDispatcher(
    IServiceScopeFactory scopes,
    TimeProvider time,
    ILogger<AgentDispatcher> logger)
{
    public async Task<IReadOnlyList<StepResult>> RunAsync(
        IEnumerable<DueStep> steps,
        int maxSteps,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxSteps, 1);

        var results = new List<StepResult>();
        foreach (var step in steps.Take(maxSteps))
        {
            results.Add(await RunStepAsync(step, cancellationToken));
        }

        return results;
    }

    // Each step gets its own scope and DbContext: it is saved as a whole or not at all.
    public async Task<StepResult> RunStepAsync(DueStep step, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(step);
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<XAgentDbContext>();

        var definition = await db.Agents.AsNoTracking()
            .Where(agent => agent.Kind == step.Agent && agent.IsEnabled)
            .OrderBy(agent => agent.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (definition is null)
        {
            return new StepResult(step, StepOutcome.NoEnabledAgent);
        }

        var agent = scope.ServiceProvider.GetServices<IPostAgent>().FirstOrDefault(candidate => candidate.Kind == step.Agent);
        if (agent is null)
        {
            return new StepResult(step, StepOutcome.NotImplemented);
        }

        var post = await db.Posts.SingleOrDefaultAsync(candidate => candidate.Id == step.PostId, cancellationToken);
        if (post is null)
        {
            return new StepResult(step, StepOutcome.Stale);
        }

        var next = PostNextStep.For(post);
        if (next.Agent != step.Agent || !next.IsDueForAgent(time.GetUtcNow()))
        {
            return new StepResult(step, StepOutcome.Stale);
        }

        var before = post.Status;
        try
        {
            await agent.RunAsync(definition, post, cancellationToken);
            if (post.Status == before)
            {
                LogNoProgress(logger, definition.Name, post.Id, before);
                return new StepResult(step, StepOutcome.NoProgress);
            }

            await db.SaveChangesAsync(cancellationToken);
            LogDone(logger, definition.Name, post.Id, before, post.Status);
            return new StepResult(step, StepOutcome.Done);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            LogFailed(logger, definition.Name, post.Id, exception);
            return new StepResult(step, StepOutcome.Failed, exception.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{Agent} moved post {PostId} from {From} to {To}")]
    private static partial void LogDone(ILogger logger, string agent, Guid postId, PostStatus from, PostStatus to);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Agent} finished without moving post {PostId} from {Status}; nothing saved")]
    private static partial void LogNoProgress(ILogger logger, string agent, Guid postId, PostStatus status);

    [LoggerMessage(Level = LogLevel.Error, Message = "{Agent} failed on post {PostId}; nothing saved, next tick will retry")]
    private static partial void LogFailed(ILogger logger, string agent, Guid postId, Exception exception);
}
