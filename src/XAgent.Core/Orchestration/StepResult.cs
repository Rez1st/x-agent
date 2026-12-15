namespace XAgent.Core.Orchestration;

public enum StepOutcome
{
    Done,
    NoEnabledAgent,
    NotImplemented,
    Stale,
    NoProgress,
    Failed
}

public sealed record StepResult(DueStep Step, StepOutcome Outcome, string? Error = null)
{
    // Only these mean the agent was actually called (and, with real agents, spent tokens).
    public bool AgentRan => Outcome is StepOutcome.Done or StepOutcome.NoProgress or StepOutcome.Failed;

    public static string Describe(IReadOnlyCollection<StepResult> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        if (results.Count == 0)
        {
            return "no steps run";
        }

        return string.Join(", ", results
            .GroupBy(result => (result.Step.Agent, result.Outcome))
            .OrderBy(group => group.Key.Agent)
            .ThenBy(group => group.Key.Outcome)
            .Select(group => $"{group.Key.Agent} {group.Key.Outcome} {group.Count()}"));
    }
}
