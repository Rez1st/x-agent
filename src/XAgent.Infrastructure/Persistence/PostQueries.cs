using Microsoft.EntityFrameworkCore;
using XAgent.Core.Posts;

namespace XAgent.Infrastructure.Persistence;

public static class PostQueries
{
    private static readonly PostStatus[] ActiveStatuses =
        Enum.GetValues<PostStatus>().Where(status => !PostStatusTransitions.IsTerminal(status)).ToArray();

    public static IQueryable<Post> ActivePosts(this XAgentDbContext db) =>
        db.Posts.AsNoTracking().Where(post => ActiveStatuses.Contains(post.Status));
}
