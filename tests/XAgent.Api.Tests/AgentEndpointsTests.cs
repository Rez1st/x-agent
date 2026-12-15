using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using XAgent.Core.Agents;
using XAgent.Core.Events;
using XAgent.Core.Orchestration;
using XAgent.Core.Posts;
using XAgent.Infrastructure.Persistence;

namespace XAgent.Api.Tests;

// Each test gets its own database file; the app migrates it on start as in Development.
public sealed class AgentEndpointsTests : IDisposable
{
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"xagent-api-tests-{Guid.NewGuid():N}.db");
    private readonly WebApplicationFactory<Program> _factory;

    public AgentEndpointsTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Storage:ConnectionString"] = $"Data Source={_databasePath}"
                }));
        });
    }

    public void Dispose()
    {
        _factory.Dispose();
        SqliteConnection.ClearAllPools();
        File.Delete(_databasePath);
    }

    [Fact]
    public async Task Health_answers_ok()
    {
        var response = await _factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("ok", (await Json(response)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Foreign_host_is_refused_in_development()
    {
        // A malicious page can point its own domain at 127.0.0.1 (DNS rebinding); only localhost is served.
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Host = "attacker.example";

        var response = await client.GetAsync("/api/agents");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Empty_office_gives_an_empty_list()
    {
        var response = await _factory.CreateClient().GetAsync("/api/agents");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, (await Json(response)).GetArrayLength());
    }

    [Fact]
    public async Task Agents_come_with_their_state_and_last_run_as_text()
    {
        var client = _factory.CreateClient();
        var time = TimeProvider.System;
        var writer = AgentDefinition.Create(AgentKind.Writer, "Автор", "промпт", TimeSpan.FromHours(1), null, time);
        writer.Enable(time);
        var critic = AgentDefinition.Create(AgentKind.Critic, "Критик", "промпт", TimeSpan.FromHours(1), null, time);
        var postId = Guid.NewGuid();
        Seed(writer, critic, AgentEvent.Record(writer, StepOutcome.Failed, time, postId, PostStatus.Idea, detail: "Claude недоступен"));

        var agents = await Json(await client.GetAsync("/api/agents"));

        Assert.Equal(2, agents.GetArrayLength());
        var writerCard = agents[0];
        Assert.Equal("Автор", writerCard.GetProperty("name").GetString());
        Assert.Equal("Writer", writerCard.GetProperty("kind").GetString());
        Assert.True(writerCard.GetProperty("enabled").GetBoolean());
        Assert.Equal("Error", writerCard.GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, writerCard.GetProperty("workingSince").ValueKind);
        var lastRun = writerCard.GetProperty("lastRun");
        Assert.Equal("Failed", lastRun.GetProperty("outcome").GetString());
        Assert.Equal(postId, lastRun.GetProperty("postId").GetGuid());
        Assert.Equal("Idea", lastRun.GetProperty("fromStatus").GetString());
        Assert.Equal("Claude недоступен", lastRun.GetProperty("detail").GetString());

        var criticCard = agents[1];
        Assert.Equal("Disabled", criticCard.GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, criticCard.GetProperty("lastRun").ValueKind);
    }

    [Fact]
    public async Task Post_counts_come_for_every_status_as_text()
    {
        var client = _factory.CreateClient();
        Seed(Post.CreateIdea("тема", TimeProvider.System), Post.CreateIdea("ещё тема", TimeProvider.System));

        var counts = await Json(await client.GetAsync("/api/posts/counts"));

        Assert.Equal(Enum.GetValues<PostStatus>().Length, counts.GetArrayLength());
        Assert.Equal("Idea", counts[0].GetProperty("status").GetString());
        Assert.Equal(2, counts[0].GetProperty("count").GetInt32());
        Assert.Equal(0, counts[1].GetProperty("count").GetInt32());
    }

    private void Seed(params object[] entities)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<XAgentDbContext>();
        db.AddRange(entities);
        db.SaveChanges();
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
}
