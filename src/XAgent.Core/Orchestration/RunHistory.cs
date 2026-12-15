namespace XAgent.Core.Orchestration;

// The last real run and how many runs in a row since the last success failed or made no progress.
public sealed record RunHistory(DateTimeOffset LastRunAt, int FailureStreak)
{
    public static RunHistory? From(IEnumerable<(DateTimeOffset OccurredAt, StepOutcome Outcome)> newestFirst)
    {
        ArgumentNullException.ThrowIfNull(newestFirst);
        DateTimeOffset? lastRunAt = null;
        var streak = 0;
        foreach (var (occurredAt, outcome) in newestFirst)
        {
            lastRunAt ??= occurredAt;
            if (outcome is not (StepOutcome.Failed or StepOutcome.NoProgress))
            {
                break;
            }

            streak++;
        }

        return lastRunAt is null ? null : new RunHistory(lastRunAt.Value, streak);
    }
}
