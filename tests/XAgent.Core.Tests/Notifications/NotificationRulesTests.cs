using XAgent.Core.Agents;
using XAgent.Core.Events;
using XAgent.Core.Notifications;
using XAgent.Core.Orchestration;
using XAgent.Core.Posts;

namespace XAgent.Core.Tests.Notifications;

public class NotificationRulesTests
{
    private readonly FixedTime _time = new(new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero));
    private readonly Guid _postId = Guid.NewGuid();

    [Fact]
    public void Reviewed_draft_goes_to_the_marketer()
    {
        var record = AgentEvent.Record(Agent(AgentKind.Critic, "Критик"), StepOutcome.Done, _time, _postId, PostStatus.Draft, PostStatus.Reviewed);

        var notification = NotificationRules.For(record);

        Assert.NotNull(notification);
        Assert.Equal(Recipient.Marketer, notification.Recipient);
        Assert.Equal(_postId, notification.PostId);
        Assert.Equal($"Черновик ждёт одобрения: пост {_postId}.", notification.Text);
    }

    [Theory]
    [InlineData(PostStatus.Draft)]
    [InlineData(PostStatus.RejectedByCritic)]
    [InlineData(PostStatus.Measured1h)]
    public void Other_moves_notify_nobody(PostStatus to)
    {
        var record = AgentEvent.Record(Agent(AgentKind.Writer, "Автор"), StepOutcome.Done, _time, _postId, PostStatus.Idea, to);

        Assert.Null(NotificationRules.For(record));
    }

    [Fact]
    public void Run_without_progress_notifies_nobody()
    {
        var record = AgentEvent.Record(Agent(AgentKind.Writer, "Автор"), StepOutcome.NoProgress, _time, _postId, PostStatus.Idea);

        Assert.Null(NotificationRules.For(record));
    }

    [Fact]
    public void Scout_ideas_notify_nobody()
    {
        var record = AgentEvent.Record(Agent(AgentKind.Scout, "Разведчик"), StepOutcome.Done, _time, detail: "3 ideas");

        Assert.Null(NotificationRules.For(record));
    }

    [Fact]
    public void Failure_on_a_post_goes_to_the_developer()
    {
        var record = AgentEvent.Record(Agent(AgentKind.Writer, "Автор"), StepOutcome.Failed, _time, _postId, PostStatus.Idea, detail: "Claude недоступен");

        var notification = NotificationRules.For(record);

        Assert.NotNull(notification);
        Assert.Equal(Recipient.Developer, notification.Recipient);
        Assert.Equal(_postId, notification.PostId);
        Assert.Equal($"Writer «Автор» упал на посте {_postId}: Claude недоступен", notification.Text);
    }

    [Fact]
    public void Scout_failure_has_no_post_and_empty_error_is_named()
    {
        var record = AgentEvent.Record(Agent(AgentKind.Scout, "Разведчик"), StepOutcome.Failed, _time);

        var notification = NotificationRules.For(record);

        Assert.NotNull(notification);
        Assert.Null(notification.PostId);
        Assert.Equal("Scout «Разведчик» упал: без текста ошибки", notification.Text);
    }

    [Fact]
    public void Repeated_failure_is_not_sent_again()
    {
        var record = AgentEvent.Record(Agent(AgentKind.Writer, "Автор"), StepOutcome.Failed, _time, _postId, PostStatus.Idea, detail: "ошибка");

        Assert.Null(NotificationRules.For(record, StepOutcome.Failed));
    }

    [Theory]
    [InlineData(StepOutcome.Done)]
    [InlineData(StepOutcome.NoProgress)]
    public void Failure_after_another_outcome_is_sent_again(StepOutcome previous)
    {
        var record = AgentEvent.Record(Agent(AgentKind.Writer, "Автор"), StepOutcome.Failed, _time, _postId, PostStatus.Idea, detail: "ошибка");

        Assert.NotNull(NotificationRules.For(record, previous));
    }

    private AgentDefinition Agent(AgentKind kind, string name) =>
        AgentDefinition.Create(kind, name, "промпт", TimeSpan.FromHours(1), null, _time);

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
