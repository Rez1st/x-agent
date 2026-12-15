using XAgent.Core.Agents;

namespace XAgent.Core.Orchestration;

public static class AgentSchedule
{
    public static IReadOnlyList<AgentKind> ScheduledKinds { get; } = [AgentKind.Scout];

    // Any real run counts, failed ones too: a broken agent must not retry every tick.
    public static bool IsDue(TimeSpan runEvery, DateTimeOffset? lastRunAt, DateTimeOffset now) =>
        lastRunAt is null || lastRunAt.Value + runEvery <= now;
}
