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
