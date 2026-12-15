using XAgent.Core.Agents;
using XAgent.Core.Orchestration;

namespace XAgent.Core.Tests.Orchestration;

public class AgentScheduleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan HalfHour = TimeSpan.FromMinutes(30);

    [Fact]
    public void Agent_that_never_ran_is_due()
    {
        Assert.True(AgentSchedule.IsDue(HalfHour, null, Now));
    }

    [Fact]
    public void Agent_is_due_exactly_after_its_interval()
    {
        var lastRun = Now - HalfHour;

        Assert.True(AgentSchedule.IsDue(HalfHour, lastRun, Now));
        Assert.False(AgentSchedule.IsDue(HalfHour, lastRun.AddSeconds(1), Now));
    }

    [Fact]
    public void Only_scout_runs_on_schedule_for_now()
    {
        Assert.Equal([AgentKind.Scout], AgentSchedule.ScheduledKinds);
    }
}
