using XAgent.Core.Agents;
using XAgent.Core.Orchestration;

namespace XAgent.Core.Tests.Agents;

public class AgentStatusTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);

    private readonly FixedTime _time = new(Now);

    [Fact]
    public void Running_agent_is_working_whatever_happened_before()
    {
        var agent = Agent(enabled: true);
        var activity = AgentActivity.Start(agent, null, _time);

        Assert.Equal(AgentState.Working, AgentStatus.For(agent, activity, StepOutcome.Failed));
        Assert.Equal(AgentState.Working, AgentStatus.For(Agent(enabled: false), activity, null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(StepOutcome.Failed)]
    public void Disabled_agent_is_disabled(StepOutcome? lastOutcome)
    {
        Assert.Equal(AgentState.Disabled, AgentStatus.For(Agent(enabled: false), null, lastOutcome));
    }

    [Fact]
    public void Last_failure_means_error()
    {
        Assert.Equal(AgentState.Error, AgentStatus.For(Agent(enabled: true), null, StepOutcome.Failed));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(StepOutcome.Done)]
    [InlineData(StepOutcome.NoProgress)]
    public void Otherwise_the_agent_sleeps(StepOutcome? lastOutcome)
    {
        Assert.Equal(AgentState.Idle, AgentStatus.For(Agent(enabled: true), null, lastOutcome));
    }

    [Fact]
    public void Activity_remembers_agent_post_and_start()
    {
        var agent = Agent(enabled: true);
        var postId = Guid.NewGuid();

        var activity = AgentActivity.Start(agent, postId, _time);

        Assert.Equal(agent.Id, activity.AgentId);
        Assert.Equal(postId, activity.PostId);
        Assert.Equal(Now, activity.StartedAt);
    }

    private AgentDefinition Agent(bool enabled)
    {
        var agent = AgentDefinition.Create(AgentKind.Writer, "Автор", "промпт", TimeSpan.FromHours(1), null, _time);
        if (enabled)
        {
            agent.Enable(_time);
        }

        return agent;
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
