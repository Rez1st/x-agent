using XAgent.Core.Agents;
using XAgent.Core.Events;
using XAgent.Core.Orchestration;
using XAgent.Core.Posts;

namespace XAgent.Core.Tests.Events;

public class AgentEventTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);

    private readonly FixedTime _time = new(Now);

    [Fact]
    public void Record_keeps_agent_snapshot_and_post_move()
    {
        var agent = AgentDefinition.Create(AgentKind.Writer, "Автор", "промпт", TimeSpan.FromHours(1), null, _time);
        var postId = Guid.NewGuid();

        var record = AgentEvent.Record(agent, StepOutcome.Done, _time, postId, PostStatus.Idea, PostStatus.Draft, "  черновик готов  ");

        Assert.NotEqual(Guid.Empty, record.Id);
        Assert.Equal(Now, record.OccurredAt);
        Assert.Equal(agent.Id, record.AgentId);
        Assert.Equal(AgentKind.Writer, record.AgentKind);
        Assert.Equal("Автор", record.AgentName);
        Assert.Equal(postId, record.PostId);
        Assert.Equal(StepOutcome.Done, record.Outcome);
        Assert.Equal(PostStatus.Idea, record.FromStatus);
        Assert.Equal(PostStatus.Draft, record.ToStatus);
        Assert.Equal("черновик готов", record.Detail);
    }

    [Fact]
    public void Scheduled_run_has_no_post()
    {
        var scout = AgentDefinition.Create(AgentKind.Scout, "Разведчик", "промпт", TimeSpan.FromHours(1), null, _time);

        var record = AgentEvent.Record(scout, StepOutcome.Done, _time, detail: "3 ideas");

        Assert.Null(record.PostId);
        Assert.Null(record.FromStatus);
        Assert.Null(record.ToStatus);
        Assert.Equal("3 ideas", record.Detail);
    }

    [Fact]
    public void Long_detail_is_cut_and_blank_detail_is_dropped()
    {
        var agent = AgentDefinition.Create(AgentKind.Critic, "Критик", "промпт", TimeSpan.FromHours(1), null, _time);

        var longRecord = AgentEvent.Record(agent, StepOutcome.Failed, _time, detail: new string('x', AgentEvent.MaxDetailLength + 50));
        var blankRecord = AgentEvent.Record(agent, StepOutcome.Failed, _time, detail: "   ");

        Assert.Equal(AgentEvent.MaxDetailLength, longRecord.Detail!.Length);
        Assert.Null(blankRecord.Detail);
    }

    [Theory]
    [InlineData(StepOutcome.NoEnabledAgent)]
    [InlineData(StepOutcome.NotImplemented)]
    [InlineData(StepOutcome.Stale)]
    public void Skips_are_not_journaled(StepOutcome outcome)
    {
        var agent = AgentDefinition.Create(AgentKind.Critic, "Критик", "промпт", TimeSpan.FromHours(1), null, _time);

        Assert.Throws<ArgumentOutOfRangeException>(() => AgentEvent.Record(agent, outcome, _time));
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
