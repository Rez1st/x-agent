using Microsoft.EntityFrameworkCore;
using XAgent.Core.Posts;

namespace XAgent.Infrastructure.Persistence;

public sealed record PostStatusCount(PostStatus Status, int Count);

public static class PostQueries
{
    private static readonly PostStatus[] ActiveStatuses =
        Enum.GetValues<PostStatus>().Where(status => !PostStatusTransitions.IsTerminal(status)).ToArray();

    // Longest-waiting first, so the step limit serves posts in turn.
    public static IQueryable<Post> ActivePosts(this XAgentDbContext db) =>
        db.Posts.AsNoTracking()
            .Where(post => ActiveStatuses.Contains(post.Status))
            .OrderBy(post => post.UpdatedAt)
            .ThenBy(post => post.Id);

    // Every status in lifecycle order, zeros included, so the office board has a fixed layout.
    public static async Task<IReadOnlyList<PostStatusCount>> StatusCountsAsync(this XAgentDbContext db, CancellationToken cancellationToken)
    {
        var counts = await db.Posts.AsNoTracking()
            .GroupBy(post => post.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Status, row => row.Count, cancellationToken);
        return Enum.GetValues<PostStatus>()
            .Select(status => new PostStatusCount(status, counts.GetValueOrDefault(status)))
            .ToList();
    }
}
