using Microsoft.EntityFrameworkCore;
using XAgent.Core.Orchestration;

namespace XAgent.Infrastructure.Persistence;

public static class AgentEventQueries
{
    // Records of one moment are ordered by Id as well, so the same journal always gives the same answer.
    public static Task<DateTimeOffset?> LastRunAsync(this XAgentDbContext db, Guid agentId, CancellationToken cancellationToken) =>
        db.AgentEvents.AsNoTracking()
            .Where(record => record.AgentId == agentId)
            .OrderByDescending(record => record.OccurredAt)
            .ThenByDescending(record => record.Id)
            .Select(record => (DateTimeOffset?)record.OccurredAt)
            .FirstOrDefaultAsync(cancellationToken);

    // postId null means the agent's runs without a post (scheduled agents).
    public static Task<StepOutcome?> LastOutcomeAsync(this XAgentDbContext db, Guid agentId, Guid? postId, CancellationToken cancellationToken) =>
        db.AgentEvents.AsNoTracking()
            .Where(record => record.AgentId == agentId && record.PostId == postId)
            .OrderByDescending(record => record.OccurredAt)
            .ThenByDescending(record => record.Id)
            .Select(record => (StepOutcome?)record.Outcome)
            .FirstOrDefaultAsync(cancellationToken);

    // One query for all due posts: runs of every agent on the post count, newest first.
    public static async Task<IReadOnlyDictionary<Guid, RunHistory>> RunHistoriesAsync(
        this XAgentDbContext db,
        IReadOnlyCollection<Guid> postIds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(postIds);
        if (postIds.Count == 0)
        {
            return new Dictionary<Guid, RunHistory>();
        }

        var ids = postIds.Select(id => (Guid?)id).ToArray();
        var runs = await db.AgentEvents.AsNoTracking()
            .Where(record => ids.Contains(record.PostId))
            .OrderByDescending(record => record.OccurredAt)
            .ThenByDescending(record => record.Id)
            .Select(record => new { PostId = record.PostId!.Value, record.OccurredAt, record.Outcome })
            .ToListAsync(cancellationToken);

        return runs
            .GroupBy(run => run.PostId)
            .ToDictionary(group => group.Key, group => RunHistory.From(group.Select(run => (run.OccurredAt, run.Outcome)))!);
    }

    // The streak only matters until the pause reaches its cap, so the last runs are enough.
    public static async Task<RunHistory?> ScheduledRunHistoryAsync(this XAgentDbContext db, Guid agentId, CancellationToken cancellationToken)
    {
        var runs = await db.AgentEvents.AsNoTracking()
            .Where(record => record.AgentId == agentId && record.PostId == null)
            .OrderByDescending(record => record.OccurredAt)
            .ThenByDescending(record => record.Id)
            .Take(32)
            .Select(record => new { record.OccurredAt, record.Outcome })
            .ToListAsync(cancellationToken);

        return RunHistory.From(runs.Select(run => (run.OccurredAt, run.Outcome)));
    }

    public static async Task<IReadOnlyList<DueStep>> DueScheduledStepsAsync(
        this XAgentDbContext db,
        DateTimeOffset now,
        RetryPolicy retries,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(retries);
        var kinds = AgentSchedule.ScheduledKinds.ToArray();
        var agents = await db.Agents.AsNoTracking()
            .Where(agent => agent.IsEnabled && kinds.Contains(agent.Kind))
            .OrderBy(agent => agent.CreatedAt)
            .ToListAsync(cancellationToken);

        var due = new List<DueStep>();
        foreach (var agent in agents)
        {
            var history = await db.ScheduledRunHistoryAsync(agent.Id, cancellationToken);
            if (retries.IsDue(history, agent.RunEvery, now))
            {
                due.Add(new DueStep(null, agent.Kind, agent.Id));
            }
        }

        return due;
    }
}
