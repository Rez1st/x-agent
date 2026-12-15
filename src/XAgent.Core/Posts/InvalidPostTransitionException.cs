namespace XAgent.Core.Posts;

public sealed class InvalidPostTransitionException(PostStatus from, PostStatus to)
    : InvalidOperationException($"Post cannot move from {from} to {to}.")
{
    public PostStatus From { get; } = from;
    public PostStatus To { get; } = to;
}
