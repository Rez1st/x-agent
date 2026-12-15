using XAgent.Core.Agents;
using XAgent.Core.Orchestration;
using XAgent.Core.Posts;

namespace XAgent.Core.Tests.Orchestration;

public class PostNextStepTests
{
    private const string Url = "https://x.com/account/status/1234567890";

    private static readonly DateTimeOffset Start = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);

    private readonly ManualTime _time = new(Start);

    [Theory]
    [InlineData(PostStatus.Idea, AgentKind.Writer)]
    [InlineData(PostStatus.Draft, AgentKind.Critic)]
    [InlineData(PostStatus.Measured72h, AgentKind.Adapter)]
    public void Agent_steps_are_due_at_once(PostStatus status, AgentKind agent)
    {
        var step = PostNextStep.For(PostIn(status));

        Assert.Equal(StepOwner.Agent, step.Owner);
        Assert.Equal(agent, step.Agent);
        Assert.Null(step.DueAt);
        Assert.True(step.IsDueForAgent(_time.Now));
    }

    [Theory]
    [InlineData(PostStatus.Reviewed)]
    [InlineData(PostStatus.Approved)]
    public void Reviewed_and_approved_posts_wait_for_marketer(PostStatus status)
    {
        var step = PostNextStep.For(PostIn(status));

        Assert.Equal(NextStep.Marketer, step);
        Assert.False(step.IsDueForAgent(_time.Now));
    }

    [Theory]
    [InlineData(PostStatus.RejectedByCritic)]
    [InlineData(PostStatus.RejectedByMarketer)]
    [InlineData(PostStatus.Analyzed)]
    public void Finished_posts_need_nothing(PostStatus status)
    {
        var step = PostNextStep.For(PostIn(status));

        Assert.Equal(NextStep.Nothing, step);
        Assert.False(step.IsDueForAgent(_time.Now));
    }

    [Theory]
    [InlineData(PostStatus.Published, 1)]
    [InlineData(PostStatus.Measured1h, 24)]
    [InlineData(PostStatus.Measured24h, 72)]
    public void Measurements_count_from_publishing(PostStatus status, int hours)
    {
        var post = PostIn(status);
        var dueAt = post.PublishedAt!.Value.AddHours(hours);

        var step = PostNextStep.For(post);

        Assert.Equal(AgentKind.Stats, step.Agent);
        Assert.Equal(dueAt, step.DueAt);
        Assert.False(step.IsDueForAgent(dueAt.AddMinutes(-1)));
        Assert.True(step.IsDueForAgent(dueAt));
        Assert.True(step.IsDueForAgent(dueAt.AddDays(1)));
    }

    [Fact]
    public void Every_status_has_a_next_step()
    {
        foreach (var status in Enum.GetValues<PostStatus>())
        {
            var step = PostNextStep.For(PostIn(status));
            Assert.Equal(PostStatusTransitions.IsTerminal(status), step.Owner == StepOwner.Nobody);
        }
    }

    [Fact]
    public void Tick_plan_sorts_posts_into_due_waiting_and_scheduled()
    {
        var idea = PostIn(PostStatus.Idea);
        var draft = PostIn(PostStatus.Draft);
        var reviewed = PostIn(PostStatus.Reviewed);
        var justPublished = PostIn(PostStatus.Published);
        var analyzed = PostIn(PostStatus.Analyzed);
        _time.Advance(TimeSpan.FromMinutes(30));

        var plan = TickPlan.Build([idea, draft, reviewed, justPublished, analyzed], _time.Now);

        Assert.Equal([new DueStep(idea.Id, AgentKind.Writer), new DueStep(draft.Id, AgentKind.Critic)], plan.Due);
        Assert.Equal(1, plan.WaitingForMarketer);
        Assert.Equal(1, plan.MeasurementsPending);
        Assert.False(plan.IsIdle);
        Assert.Equal("due: Writer 1, Critic 1; waiting for marketer: 1; measurements scheduled: 1", plan.Describe());
    }

    [Fact]
    public void Measurement_becomes_due_after_an_hour()
    {
        var published = PostIn(PostStatus.Published);
        _time.Advance(TimeSpan.FromHours(1));

        var plan = TickPlan.Build([published], _time.Now);

        Assert.Equal([new DueStep(published.Id, AgentKind.Stats)], plan.Due);
        Assert.Equal(0, plan.MeasurementsPending);
    }

    [Fact]
    public void Empty_plan_is_idle()
    {
        var plan = TickPlan.Build([], _time.Now);

        Assert.True(plan.IsIdle);
        Assert.Equal("due: none; waiting for marketer: 0; measurements scheduled: 0", plan.Describe());
    }

    [Fact]
    public void Broken_post_is_set_aside_and_the_others_still_run()
    {
        var broken = PostIn(PostStatus.Published);
        typeof(Post).GetProperty(nameof(Post.PublishedAt))!.SetValue(broken, null);
        var idea = PostIn(PostStatus.Idea);

        var plan = TickPlan.Build([broken, idea], _time.Now);

        Assert.Equal([new DueStep(idea.Id, AgentKind.Writer)], plan.Due);
        Assert.Equal([broken.Id], plan.Broken);
        Assert.Equal("due: Writer 1; waiting for marketer: 0; measurements scheduled: 0; broken: 1", plan.Describe());
    }

    [Fact]
    public void Plan_with_only_broken_posts_is_not_idle()
    {
        var broken = PostIn(PostStatus.Measured1h);
        typeof(Post).GetProperty(nameof(Post.PublishedAt))!.SetValue(broken, null);

        var plan = TickPlan.Build([broken], _time.Now);

        Assert.Empty(plan.Due);
        Assert.False(plan.IsIdle);
    }

    private Post PostIn(PostStatus status)
    {
        var post = Post.CreateIdea("тема", _time);
        if (status == PostStatus.Idea) return post;

        post.WriteDraft("текст", "гипотеза", isPromo: false, _time);
        if (status == PostStatus.Draft) return post;

        if (status == PostStatus.RejectedByCritic)
        {
            post.RejectByCritic("причина", _time);
            return post;
        }

        post.MarkReviewed(_time);
        if (status == PostStatus.Reviewed) return post;

        if (status == PostStatus.RejectedByMarketer)
        {
            post.RejectByMarketer("причина", _time);
            return post;
        }

        post.Approve(_time);
        if (status == PostStatus.Approved) return post;

        post.MarkPublished(Url, "текст", _time);
        while (post.Status != status && post.Status != PostStatus.Measured72h)
        {
            post.AdvanceMeasurement(_time);
        }

        if (status == PostStatus.Analyzed)
        {
            post.MarkAnalyzed(_time);
        }

        Assert.Equal(status, post.Status);
        return post;
    }

    private sealed class ManualTime(DateTimeOffset start) : TimeProvider
    {
        public DateTimeOffset Now { get; private set; } = start;

        public void Advance(TimeSpan by) => Now = Now.Add(by);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
