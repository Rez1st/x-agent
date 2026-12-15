using Microsoft.EntityFrameworkCore;
using XAgent.Core.Orchestration;

namespace XAgent.Infrastructure.Persistence;

public static class AgentEventQueries
{
    public static Task<DateTimeOffset?> LastRunAsync(this XAgentDbContext db, Guid agentId, CancellationToken cancellationToken) =>
        db.AgentEvents.AsNoTracking()
            .Where(record => record.AgentId == agentId)
            .OrderByDescending(record => record.OccurredAt)
            .Select(record => (DateTimeOffset?)record.OccurredAt)
            .FirstOrDefaultAsync(cancellationToken);

    // postId null means the agent's runs without a post (scheduled agents).
    public static Task<StepOutcome?> LastOutcomeAsync(this XAgentDbContext db, Guid agentId, Guid? postId, CancellationToken cancellationToken) =>
        db.AgentEvents.AsNoTracking()
            .Where(record => record.AgentId == agentId && record.PostId == postId)
            .OrderByDescending(record => record.OccurredAt)
            .Select(record => (StepOutcome?)record.Outcome)
            .FirstOrDefaultAsync(cancellationToken);

    public static async Task<IReadOnlyList<DueStep>> DueScheduledStepsAsync(
        this XAgentDbContext db,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var kinds = AgentSchedule.ScheduledKinds.ToArray();
        var agents = await db.Agents.AsNoTracking()
            .Where(agent => agent.IsEnabled && kinds.Contains(agent.Kind))
            .OrderBy(agent => agent.CreatedAt)
            .ToListAsync(cancellationToken);

        var due = new List<DueStep>();
        foreach (var agent in agents)
        {
            var lastRun = await db.LastRunAsync(agent.Id, cancellationToken);
            if (AgentSchedule.IsDue(agent.RunEvery, lastRun, now))
            {
                due.Add(new DueStep(null, agent.Kind, agent.Id));
            }
        }

        return due;
    }
}
