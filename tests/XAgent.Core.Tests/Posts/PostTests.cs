using XAgent.Core.Posts;

namespace XAgent.Core.Tests.Posts;

public class PostTests
{
    private const string Url = "https://x.com/account/status/1234567890";

    private readonly ManualTime _time = new(new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public void CreateIdea_starts_as_idea()
    {
        var post = Post.CreateIdea("  машинный перевод  ", _time);

        Assert.NotEqual(Guid.Empty, post.Id);
        Assert.Equal(PostStatus.Idea, post.Status);
        Assert.Equal("машинный перевод", post.Topic);
        Assert.Equal(_time.Now, post.CreatedAt);
        Assert.Equal(_time.Now, post.UpdatedAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void CreateIdea_needs_a_topic(string topic)
    {
        Assert.Throws<ArgumentException>(() => Post.CreateIdea(topic, _time));
    }

    [Fact]
    public void Happy_path_reaches_analyzed()
    {
        var post = Post.CreateIdea("тема", _time);

        _time.Advance();
        post.WriteDraft("текст", "гипотеза", isPromo: true, _time);
        Assert.Equal(PostStatus.Draft, post.Status);
        Assert.Equal("текст", post.DraftText);
        Assert.Equal("гипотеза", post.Hypothesis);
        Assert.True(post.IsPromo);
        Assert.Equal(_time.Now, post.UpdatedAt);

        post.MarkReviewed(_time);
        post.Approve(_time);
        Assert.Null(post.PublishedAt);
        _time.Advance();
        var publishedAt = _time.Now;
        post.MarkPublished(Url, "опубликованный текст", _time);
        Assert.Equal(PostStatus.Published, post.Status);
        Assert.Equal(publishedAt, post.PublishedAt);
        Assert.Equal(new Uri(Url), post.PostUrl);
        Assert.Equal("опубликованный текст", post.PublishedText);

        post.AdvanceMeasurement(_time);
        Assert.Equal(PostStatus.Measured1h, post.Status);
        post.AdvanceMeasurement(_time);
        Assert.Equal(PostStatus.Measured24h, post.Status);
        post.AdvanceMeasurement(_time);
        Assert.Equal(PostStatus.Measured72h, post.Status);

        _time.Advance();
        post.MarkAnalyzed(_time);
        Assert.Equal(PostStatus.Analyzed, post.Status);
        Assert.Equal(publishedAt, post.PublishedAt);
        Assert.Equal(_time.Now, post.UpdatedAt);
        Assert.True(post.CreatedAt < post.UpdatedAt);
    }

    [Fact]
    public void Critic_rejection_is_final()
    {
        var post = Drafted();

        post.RejectByCritic("звучит как ИИ", _time);

        Assert.Equal(PostStatus.RejectedByCritic, post.Status);
        Assert.Equal("звучит как ИИ", post.RejectionReason);
        Assert.Throws<InvalidPostTransitionException>(() => post.MarkReviewed(_time));
    }

    [Fact]
    public void Marketer_can_reject_after_approval()
    {
        var post = Drafted();
        post.MarkReviewed(_time);
        post.Approve(_time);

        post.RejectByMarketer("не к месту", _time);

        Assert.Equal(PostStatus.RejectedByMarketer, post.Status);
        Assert.Equal("не к месту", post.RejectionReason);
    }

    [Fact]
    public void Rejection_needs_a_reason()
    {
        var post = Drafted();

        Assert.Throws<ArgumentException>(() => post.RejectByCritic(" ", _time));
        Assert.Equal(PostStatus.Draft, post.Status);
    }

    [Fact]
    public void Cannot_skip_review()
    {
        var post = Drafted();

        var error = Assert.Throws<InvalidPostTransitionException>(() => post.Approve(_time));

        Assert.Equal(PostStatus.Draft, error.From);
        Assert.Equal(PostStatus.Approved, error.To);
    }

    [Fact]
    public void Failed_move_changes_nothing()
    {
        var post = Post.CreateIdea("тема", _time);
        var updatedAt = post.UpdatedAt;
        _time.Advance();

        Assert.Throws<InvalidPostTransitionException>(() => post.MarkPublished(Url, "текст", _time));

        Assert.Equal(PostStatus.Idea, post.Status);
        Assert.Null(post.PostUrl);
        Assert.Null(post.PublishedText);
        Assert.Null(post.PublishedAt);
        Assert.Equal(updatedAt, post.UpdatedAt);
    }

    [Fact]
    public void Draft_cannot_be_written_twice()
    {
        var post = Drafted();

        Assert.Throws<InvalidPostTransitionException>(() => post.WriteDraft("ещё", "ещё", false, _time));
        Assert.Equal("текст", post.DraftText);
    }

    [Theory]
    [InlineData("https://x.com/a/status/1")]
    [InlineData("https://twitter.com/a/status/1")]
    [InlineData("https://www.x.com/a/status/1")]
    [InlineData("https://mobile.twitter.com/a/status/1")]
    [InlineData("  https://X.com/a/status/1  ")]
    public void Published_url_on_x_is_accepted(string url)
    {
        var post = Approved();

        post.MarkPublished(url, "текст", _time);

        Assert.Equal(PostStatus.Published, post.Status);
    }

    [Theory]
    [InlineData("")]
    [InlineData("x.com/a/status/1")]
    [InlineData("http://x.com/a/status/1")]
    [InlineData("https://example.com/a/status/1")]
    [InlineData("https://notx.com/a/status/1")]
    [InlineData("https://x.com.evil.example/a/status/1")]
    public void Published_url_outside_x_is_rejected(string url)
    {
        var post = Approved();

        Assert.Throws<ArgumentException>(() => post.MarkPublished(url, "текст", _time));
        Assert.Equal(PostStatus.Approved, post.Status);
    }

    [Fact]
    public void Measurement_needs_a_published_post()
    {
        var post = Approved();

        Assert.Throws<InvalidPostTransitionException>(() => post.AdvanceMeasurement(_time));
    }

    [Fact]
    public void Measurement_stops_at_72h()
    {
        var post = Approved();
        post.MarkPublished(Url, "текст", _time);
        post.AdvanceMeasurement(_time);
        post.AdvanceMeasurement(_time);
        post.AdvanceMeasurement(_time);

        Assert.Throws<InvalidPostTransitionException>(() => post.AdvanceMeasurement(_time));
        Assert.Equal(PostStatus.Measured72h, post.Status);
    }

    [Fact]
    public void Analysis_waits_for_72h()
    {
        var post = Approved();
        post.MarkPublished(Url, "текст", _time);
        post.AdvanceMeasurement(_time);

        Assert.Throws<InvalidPostTransitionException>(() => post.MarkAnalyzed(_time));
    }

    private Post Drafted()
    {
        var post = Post.CreateIdea("тема", _time);
        post.WriteDraft("текст", "гипотеза", isPromo: false, _time);
        return post;
    }

    private Post Approved()
    {
        var post = Drafted();
        post.MarkReviewed(_time);
        post.Approve(_time);
        return post;
    }

    private sealed class ManualTime(DateTimeOffset start) : TimeProvider
    {
        public DateTimeOffset Now { get; private set; } = start;

        public void Advance() => Now = Now.AddMinutes(5);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
