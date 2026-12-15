using XAgent.Core.Agents;
using XAgent.Core.Posts;

namespace XAgent.Core.Orchestration;

public static class PostNextStep
{
    public static readonly TimeSpan FirstMeasurement = TimeSpan.FromHours(1);
    public static readonly TimeSpan SecondMeasurement = TimeSpan.FromHours(24);
    public static readonly TimeSpan ThirdMeasurement = TimeSpan.FromHours(72);

    public static NextStep For(Post post)
    {
        ArgumentNullException.ThrowIfNull(post);
        return post.Status switch
        {
            PostStatus.Idea => NextStep.ForAgent(AgentKind.Writer),
            PostStatus.Draft => NextStep.ForAgent(AgentKind.Critic),
            PostStatus.Reviewed or PostStatus.Approved => NextStep.Marketer,
            PostStatus.Published => Measurement(post, FirstMeasurement),
            PostStatus.Measured1h => Measurement(post, SecondMeasurement),
            PostStatus.Measured24h => Measurement(post, ThirdMeasurement),
            PostStatus.Measured72h => NextStep.ForAgent(AgentKind.Adapter),
            PostStatus.RejectedByCritic or PostStatus.RejectedByMarketer or PostStatus.Analyzed => NextStep.Nothing,
            _ => throw new ArgumentOutOfRangeException(nameof(post), post.Status, "Unknown post status.")
        };
    }

    private static NextStep Measurement(Post post, TimeSpan afterPublishing)
    {
        var publishedAt = post.PublishedAt
            ?? throw new InvalidOperationException($"Post {post.Id} is {post.Status} but has no PublishedAt.");
        return NextStep.ForAgent(AgentKind.Stats, publishedAt + afterPublishing);
    }
}
