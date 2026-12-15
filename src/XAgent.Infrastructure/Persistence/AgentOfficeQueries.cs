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
    // Three queries whatever the number of agents: definitions, running marks, latest run of each agent.
    public static async Task<IReadOnlyList<AgentCard>> AgentCardsAsync(this XAgentDbContext db, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var agents = await db.Agents.AsNoTracking().ToListAsync(cancellationToken);
        var activities = await db.AgentActivities.AsNoTracking().ToDictionaryAsync(activity => activity.AgentId, cancellationToken);
        var lastRuns = await db.AgentEvents.AsNoTracking()
            .GroupBy(record => record.AgentId)
            .Select(group => group.OrderByDescending(record => record.OccurredAt).ThenByDescending(record => record.Id).First())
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
