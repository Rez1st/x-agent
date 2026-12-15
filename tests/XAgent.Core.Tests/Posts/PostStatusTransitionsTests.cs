using XAgent.Core.Posts;

namespace XAgent.Core.Tests.Posts;

public class PostStatusTransitionsTests
{
    [Fact]
    public void Every_status_has_an_entry()
    {
        foreach (var status in Enum.GetValues<PostStatus>())
        {
            Assert.True(PostStatusTransitions.Allowed.ContainsKey(status), $"{status} is missing.");
        }
    }

    [Theory]
    [InlineData(PostStatus.Idea, PostStatus.Draft)]
    [InlineData(PostStatus.Draft, PostStatus.Reviewed)]
    [InlineData(PostStatus.Draft, PostStatus.RejectedByCritic)]
    [InlineData(PostStatus.Reviewed, PostStatus.Approved)]
    [InlineData(PostStatus.Reviewed, PostStatus.RejectedByMarketer)]
    [InlineData(PostStatus.Approved, PostStatus.Published)]
    [InlineData(PostStatus.Approved, PostStatus.RejectedByMarketer)]
    [InlineData(PostStatus.Published, PostStatus.Measured1h)]
    [InlineData(PostStatus.Measured1h, PostStatus.Measured24h)]
    [InlineData(PostStatus.Measured24h, PostStatus.Measured72h)]
    [InlineData(PostStatus.Measured72h, PostStatus.Analyzed)]
    public void Allowed_moves(PostStatus from, PostStatus to)
    {
        Assert.True(PostStatusTransitions.CanMove(from, to));
    }

    [Theory]
    [InlineData(PostStatus.Idea, PostStatus.Published)]
    [InlineData(PostStatus.Draft, PostStatus.Approved)]
    [InlineData(PostStatus.Reviewed, PostStatus.Published)]
    [InlineData(PostStatus.Published, PostStatus.RejectedByMarketer)]
    [InlineData(PostStatus.Measured1h, PostStatus.Measured72h)]
    [InlineData(PostStatus.Analyzed, PostStatus.Idea)]
    [InlineData(PostStatus.Draft, PostStatus.Draft)]
    public void Forbidden_moves(PostStatus from, PostStatus to)
    {
        Assert.False(PostStatusTransitions.CanMove(from, to));
    }

    [Theory]
    [InlineData(PostStatus.RejectedByCritic)]
    [InlineData(PostStatus.RejectedByMarketer)]
    [InlineData(PostStatus.Analyzed)]
    public void Terminal_statuses_have_no_way_out(PostStatus status)
    {
        Assert.True(PostStatusTransitions.IsTerminal(status));
        Assert.Empty(PostStatusTransitions.Allowed[status]);
    }

    [Fact]
    public void Only_three_statuses_are_terminal()
    {
        var terminal = Enum.GetValues<PostStatus>().Where(PostStatusTransitions.IsTerminal);

        Assert.Equal(
            [PostStatus.RejectedByCritic, PostStatus.RejectedByMarketer, PostStatus.Analyzed],
            terminal.Order());
    }
}
