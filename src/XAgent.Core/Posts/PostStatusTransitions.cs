namespace XAgent.Core.Posts;

public static class PostStatusTransitions
{
    public static IReadOnlyDictionary<PostStatus, IReadOnlyList<PostStatus>> Allowed { get; } =
        new Dictionary<PostStatus, IReadOnlyList<PostStatus>>
        {
            [PostStatus.Idea] = [PostStatus.Draft],
            [PostStatus.Draft] = [PostStatus.Reviewed, PostStatus.RejectedByCritic],
            [PostStatus.Reviewed] = [PostStatus.Approved, PostStatus.RejectedByMarketer],
            [PostStatus.RejectedByCritic] = [],
            [PostStatus.Approved] = [PostStatus.Published, PostStatus.RejectedByMarketer],
            [PostStatus.RejectedByMarketer] = [],
            [PostStatus.Published] = [PostStatus.Measured1h],
            [PostStatus.Measured1h] = [PostStatus.Measured24h],
            [PostStatus.Measured24h] = [PostStatus.Measured72h],
            [PostStatus.Measured72h] = [PostStatus.Analyzed],
            [PostStatus.Analyzed] = []
        };

    public static bool CanMove(PostStatus from, PostStatus to) =>
        Allowed.TryGetValue(from, out var next) && next.Contains(to);

    public static bool IsTerminal(PostStatus status) =>
        Allowed.TryGetValue(status, out var next) && next.Count == 0;
}
