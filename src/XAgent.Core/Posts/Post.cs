namespace XAgent.Core.Posts;

public sealed class Post
{
    private static readonly string[] XHosts = ["x.com", "twitter.com"];

    private Post()
    {
    }

    public Guid Id { get; private set; }
    public PostStatus Status { get; private set; }
    public string Topic { get; private set; } = "";
    public string? DraftText { get; private set; }
    public string? Hypothesis { get; private set; }
    public bool IsPromo { get; private set; }
    public string? PublishedText { get; private set; }
    public Uri? PostUrl { get; private set; }
    public DateTimeOffset? PublishedAt { get; private set; }
    public string? RejectionReason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public static Post CreateIdea(string topic, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        var now = time.GetUtcNow();
        return new Post
        {
            Id = Guid.CreateVersion7(now),
            Status = PostStatus.Idea,
            Topic = Required(topic, nameof(topic)),
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void WriteDraft(string text, string hypothesis, bool isPromo, TimeProvider time)
    {
        var draftText = Required(text, nameof(text));
        var draftHypothesis = Required(hypothesis, nameof(hypothesis));
        MoveTo(PostStatus.Draft, time);
        DraftText = draftText;
        Hypothesis = draftHypothesis;
        IsPromo = isPromo;
    }

    public void MarkReviewed(TimeProvider time) => MoveTo(PostStatus.Reviewed, time);

    public void RejectByCritic(string reason, TimeProvider time)
    {
        var rejection = Required(reason, nameof(reason));
        MoveTo(PostStatus.RejectedByCritic, time);
        RejectionReason = rejection;
    }

    public void Approve(TimeProvider time) => MoveTo(PostStatus.Approved, time);

    public void RejectByMarketer(string reason, TimeProvider time)
    {
        var rejection = Required(reason, nameof(reason));
        MoveTo(PostStatus.RejectedByMarketer, time);
        RejectionReason = rejection;
    }

    public void MarkPublished(string url, string publishedText, TimeProvider time)
    {
        var postUrl = XPostUrl(url);
        var text = Required(publishedText, nameof(publishedText));
        MoveTo(PostStatus.Published, time);
        PostUrl = postUrl;
        PublishedText = text;
        PublishedAt = UpdatedAt;
    }

    public void AdvanceMeasurement(TimeProvider time)
    {
        var next = Status switch
        {
            PostStatus.Published => PostStatus.Measured1h,
            PostStatus.Measured1h => PostStatus.Measured24h,
            PostStatus.Measured24h => PostStatus.Measured72h,
            _ => throw new InvalidPostTransitionException(Status, PostStatus.Measured1h)
        };
        MoveTo(next, time);
    }

    public void MarkAnalyzed(TimeProvider time) => MoveTo(PostStatus.Analyzed, time);

    private void MoveTo(PostStatus next, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        if (!PostStatusTransitions.CanMove(Status, next))
        {
            throw new InvalidPostTransitionException(Status, next);
        }

        Status = next;
        UpdatedAt = time.GetUtcNow();
    }

    private static string Required(string? value, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, name);
        return value.Trim();
    }

    private static Uri XPostUrl(string? url)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url, nameof(url));
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !XHosts.Any(host => uri.Host == host || uri.Host.EndsWith("." + host, StringComparison.Ordinal)))
        {
            throw new ArgumentException("Post URL must be an absolute https link on x.com or twitter.com.", nameof(url));
        }

        return uri;
    }
}
