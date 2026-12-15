using Microsoft.EntityFrameworkCore;
using XAgent.Core.Posts;

namespace XAgent.Infrastructure.Persistence;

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
}
