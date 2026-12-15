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
    public static AgentState For(AgentDefinition agent, AgentActivity? activity, StepOutcome? lastOutcome)
    {
        ArgumentNullException.ThrowIfNull(agent);
        if (activity is not null)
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
