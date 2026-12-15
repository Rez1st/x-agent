using XAgent.Infrastructure.Persistence;

namespace XAgent.Api.Endpoints;

public static class AgentEndpoints
{
    // Everything the web app reads lives under /api (the prefix Azure Static Web Apps expects too).
    public static IEndpointRouteBuilder MapAgentEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");
        api.MapGet("/agents", (XAgentDbContext db, TimeProvider time, CancellationToken cancellationToken) =>
                db.AgentCardsAsync(time.GetUtcNow(), cancellationToken))
            .WithName("GetAgents");
        return app;
    }
}
