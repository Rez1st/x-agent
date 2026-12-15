using XAgent.Infrastructure.Persistence;

namespace XAgent.Api.Endpoints;

public static class PostEndpoints
{
    public static IEndpointRouteBuilder MapPostEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");
        api.MapGet("/posts/counts", (XAgentDbContext db, CancellationToken cancellationToken) => db.StatusCountsAsync(cancellationToken))
            .WithName("GetPostCounts");
        return app;
    }
}
