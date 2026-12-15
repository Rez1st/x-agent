namespace XAgent.Core.Orchestration;

// Each failure in a row doubles the pause before the next attempt, up to MaxDelay.
// Attempts never stop completely, so a stuck post needs no manual unblocking and costs at most a few runs a day.
public sealed class RetryPolicy
{
    public static readonly TimeSpan DefaultBaseDelay = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan DefaultMaxDelay = TimeSpan.FromHours(6);

    public RetryPolicy(TimeSpan baseDelay, TimeSpan maxDelay)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(baseDelay, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxDelay, baseDelay);
        BaseDelay = baseDelay;
        MaxDelay = maxDelay;
    }

    public static RetryPolicy Default { get; } = new(DefaultBaseDelay, DefaultMaxDelay);

    public TimeSpan BaseDelay { get; }
    public TimeSpan MaxDelay { get; }

    public TimeSpan Delay(int failureStreak)
    {
        if (failureStreak <= 0)
        {
            return TimeSpan.Zero;
        }

        var ticks = BaseDelay.Ticks * Math.Pow(2, Math.Min(failureStreak - 1, 30));
        return ticks >= MaxDelay.Ticks ? MaxDelay : TimeSpan.FromTicks((long)ticks);
    }

    public bool IsDue(RunHistory? history, DateTimeOffset now) =>
        history is null || history.LastRunAt + Delay(history.FailureStreak) <= now;

    // A scheduled agent waits for its own interval or the retry pause, whichever is longer.
    public bool IsDue(RunHistory? history, TimeSpan runEvery, DateTimeOffset now) =>
        history is null || history.LastRunAt + Max(runEvery, Delay(history.FailureStreak)) <= now;

    private static TimeSpan Max(TimeSpan first, TimeSpan second) => first >= second ? first : second;
}
