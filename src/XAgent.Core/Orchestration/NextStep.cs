using XAgent.Core.Agents;

namespace XAgent.Core.Orchestration;

public enum StepOwner
{
    Nobody,
    Agent,
    Marketer
}

public sealed record NextStep(StepOwner Owner, AgentKind? Agent, DateTimeOffset? DueAt)
{
    public static NextStep Nothing { get; } = new(StepOwner.Nobody, null, null);

    public static NextStep Marketer { get; } = new(StepOwner.Marketer, null, null);

    public static NextStep ForAgent(AgentKind agent, DateTimeOffset? dueAt = null) => new(StepOwner.Agent, agent, dueAt);

    public bool IsDueForAgent(DateTimeOffset now) => Owner == StepOwner.Agent && (DueAt is null || DueAt <= now);
}
