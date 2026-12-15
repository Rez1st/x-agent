using XAgent.Core.Orchestration;

namespace XAgent.Core.Agents;

public enum AgentState
{
    Idle,
    Working,
    Error,
    Disabled
}

public static class AgentStatus
{
    // A running agent is shown as working even if it was disabled meanwhile or failed last time.
    // An expired mark is a run that crashed or hung; it no longer counts as working.
    public static AgentState For(AgentDefinition agent, AgentActivity? activity, StepOutcome? lastOutcome, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(agent);
        if (activity is not null && activity.IsLiveAt(now))
        {
            return AgentState.Working;
        }

        if (!agent.IsEnabled)
        {
            return AgentState.Disabled;
        }

        return lastOutcome == StepOutcome.Failed ? AgentState.Error : AgentState.Idle;
    }
}
