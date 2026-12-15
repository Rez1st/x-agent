using XAgent.Infrastructure.Persistence;

namespace XAgent.Api.Endpoints;

public static class AgentEndpoints
{
    // Everything the web app reads lives under /api (the prefix Azure Static Web Apps expects too).
    public static IEndpointRouteBuilder MapAgentEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");
        api.MapGet("/agents", (XAgentDbContext db, CancellationToken cancellationToken) => db.AgentCardsAsync(cancellationToken))
            .WithName("GetAgents");
        return app;
    }
}
