using XAgent.Core.Agents;
using XAgent.Core.Orchestration;

namespace XAgent.Core.Tests.Orchestration;

public class RetryPolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);

    private readonly RetryPolicy _policy = RetryPolicy.Default;

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 5)]
    [InlineData(2, 10)]
    [InlineData(3, 20)]
    [InlineData(7, 320)]
    [InlineData(8, 360)]
    [InlineData(1000, 360)]
    public void Pause_doubles_with_each_failure_up_to_the_cap(int streak, int minutes)
    {
        Assert.Equal(TimeSpan.FromMinutes(minutes), _policy.Delay(streak));
    }

    [Fact]
    public void Post_without_history_or_failures_is_due_at_once()
    {
        Assert.True(_policy.IsDue(null, Now));
        Assert.True(_policy.IsDue(new RunHistory(Now, 0), Now));
    }

    [Fact]
    public void Failed_post_waits_out_its_pause()
    {
        var history = new RunHistory(Now, 2);

        Assert.False(_policy.IsDue(history, Now.AddMinutes(9)));
        Assert.True(_policy.IsDue(history, Now.AddMinutes(10)));
    }

    [Fact]
    public void Scheduled_agent_waits_for_the_longer_of_interval_and_pause()
    {
        Assert.True(_policy.IsDue(null, TimeSpan.FromHours(1), Now));
        Assert.False(_policy.IsDue(new RunHistory(Now, 0), TimeSpan.FromHours(1), Now.AddMinutes(59)));
        Assert.True(_policy.IsDue(new RunHistory(Now, 1), TimeSpan.FromHours(1), Now.AddHours(1)));
        Assert.False(_policy.IsDue(new RunHistory(Now, 3), TimeSpan.FromMinutes(1), Now.AddMinutes(19)));
        Assert.True(_policy.IsDue(new RunHistory(Now, 3), TimeSpan.FromMinutes(1), Now.AddMinutes(20)));
    }

    [Fact]
    public void Policy_rejects_impossible_delays()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RetryPolicy(TimeSpan.Zero, TimeSpan.FromHours(1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RetryPolicy(TimeSpan.FromHours(1), TimeSpan.FromMinutes(5)));
    }

    [Fact]
    public void History_counts_failures_since_the_last_success()
    {
        var history = RunHistory.From(
        [
            (Now, StepOutcome.Failed),
            (Now.AddMinutes(-5), StepOutcome.NoProgress),
            (Now.AddMinutes(-10), StepOutcome.Done),
            (Now.AddMinutes(-15), StepOutcome.Failed)
        ]);

        Assert.Equal(new RunHistory(Now, 2), history);
    }

    [Fact]
    public void Success_resets_the_streak_and_no_runs_mean_no_history()
    {
        Assert.Equal(new RunHistory(Now, 0), RunHistory.From([(Now, StepOutcome.Done), (Now.AddMinutes(-5), StepOutcome.Failed)]));
        Assert.Null(RunHistory.From([]));
    }

    [Fact]
    public void Failing_post_steps_aside_and_healthy_post_keeps_its_place()
    {
        var failing = Guid.NewGuid();
        var healthy = Guid.NewGuid();
        var plan = new TickPlan([new DueStep(failing, AgentKind.Writer), new DueStep(healthy, AgentKind.Writer)], 0, 0, []);
        var histories = new Dictionary<Guid, RunHistory>
        {
            [failing] = new(Now, 1),
            [healthy] = new(Now.AddMinutes(-1), 0)
        };

        var ready = plan.WithRetries(histories, _policy, Now.AddMinutes(4));

        Assert.Equal([new DueStep(healthy, AgentKind.Writer)], ready.Due);
        Assert.Equal(1, ready.BackingOff);
        Assert.False(ready.IsIdle);
        Assert.Equal("due: Writer 1; waiting for marketer: 0; measurements scheduled: 0; backing off: 1", ready.Describe());
        Assert.Equal(2, plan.WithRetries(histories, _policy, Now.AddMinutes(5)).Due.Count);
    }

    [Fact]
    public void Plan_waiting_only_for_retries_is_not_idle()
    {
        var postId = Guid.NewGuid();
        var plan = new TickPlan([new DueStep(postId, AgentKind.Critic)], 0, 0, []);

        var ready = plan.WithRetries(new Dictionary<Guid, RunHistory> { [postId] = new(Now, 1) }, _policy, Now);

        Assert.Empty(ready.Due);
        Assert.False(ready.IsIdle);
    }
}
