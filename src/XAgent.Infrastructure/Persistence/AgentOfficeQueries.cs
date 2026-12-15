using Microsoft.EntityFrameworkCore;
using XAgent.Core.Agents;
using XAgent.Core.Orchestration;
using XAgent.Core.Posts;

namespace XAgent.Infrastructure.Persistence;

public sealed record AgentLastRun(
    DateTimeOffset At,
    StepOutcome Outcome,
    Guid? PostId,
    PostStatus? FromStatus,
    PostStatus? ToStatus,
    string? Detail);

public sealed record AgentCard(
    Guid Id,
    string Name,
    AgentKind Kind,
    bool Enabled,
    AgentState State,
    DateTimeOffset? WorkingSince,
    Guid? WorkingOnPostId,
    AgentLastRun? LastRun);

public static class AgentOfficeQueries
{
    // Four small queries whatever the size of the journal: definitions, running marks, the id of each
    // agent's latest run (one index seek per agent) and those runs. The Api answers this every few seconds.
    public static async Task<IReadOnlyList<AgentCard>> AgentCardsAsync(this XAgentDbContext db, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var agents = await db.Agents.AsNoTracking().ToListAsync(cancellationToken);
        var activities = await db.AgentActivities.AsNoTracking().ToDictionaryAsync(activity => activity.AgentId, cancellationToken);
        var lastRunIds = await db.Agents.AsNoTracking()
            .Select(agent => db.AgentEvents
                .Where(record => record.AgentId == agent.Id)
                .OrderByDescending(record => record.OccurredAt)
                .ThenByDescending(record => record.Id)
                .Select(record => (Guid?)record.Id)
                .FirstOrDefault())
            .ToListAsync(cancellationToken);
        var ranIds = lastRunIds.OfType<Guid>().ToList();
        var lastRuns = await db.AgentEvents.AsNoTracking()
            .Where(record => ranIds.Contains(record.Id))
            .ToDictionaryAsync(record => record.AgentId, cancellationToken);

        return agents
            .OrderBy(agent => agent.Kind)
            .ThenBy(agent => agent.Name, StringComparer.Ordinal)
            .Select(agent =>
            {
                var activity = activities.GetValueOrDefault(agent.Id) is { } mark && mark.IsLiveAt(now) ? mark : null;
                var last = lastRuns.GetValueOrDefault(agent.Id);
                return new AgentCard(
                    agent.Id,
                    agent.Name,
                    agent.Kind,
                    agent.IsEnabled,
                    AgentStatus.For(agent, activity, last?.Outcome, now),
                    activity?.StartedAt,
                    activity?.PostId,
                    last is null ? null : new AgentLastRun(last.OccurredAt, last.Outcome, last.PostId, last.FromStatus, last.ToStatus, last.Detail));
            })
            .ToList();
    }
}
