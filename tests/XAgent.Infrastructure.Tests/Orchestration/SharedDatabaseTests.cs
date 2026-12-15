using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using XAgent.Core.Agents;
using XAgent.Core.Orchestration;
using XAgent.Core.Posts;
using XAgent.Infrastructure.Orchestration;
using XAgent.Infrastructure.Persistence;

namespace XAgent.Infrastructure.Tests.Orchestration;

// Two Workers on one database file, each with its own connections, as in real life.
public sealed class SharedDatabaseTests : IDisposable
{
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"xagent-shared-tests-{Guid.NewGuid():N}.db");
    private readonly List<ServiceProvider> _providers = [];

    public void Dispose()
    {
        foreach (var provider in _providers)
        {
            provider.Dispose();
        }

        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            File.Delete(_databasePath + suffix);
        }
    }

    [Fact]
    public async Task Database_runs_in_wal_mode()
    {
        var worker = await Worker();

        await using var scope = worker.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<XAgentDbContext>();
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode;";

        Assert.Equal("wal", (string?)await command.ExecuteScalarAsync());
    }

    [Fact]
    public async Task Agent_running_in_one_worker_is_not_started_in_another()
    {
        var second = new DraftingAgent();
        var secondWorker = await Worker(second);
        StepResult? secondResult = null;
        var firstWorker = await Worker(new DraftingAgent(async () =>
            secondResult = await secondWorker.GetRequiredService<AgentDispatcher>()
                .RunStepAsync(new DueStep(await SavedIdeaAsync(secondWorker), AgentKind.Writer), CancellationToken.None)));
        await SaveEnabledWriterAsync(firstWorker);
        var idea = await SavedIdeaAsync(firstWorker);

        var firstResult = await firstWorker.GetRequiredService<AgentDispatcher>()
            .RunStepAsync(new DueStep(idea, AgentKind.Writer), CancellationToken.None);

        Assert.Equal(StepOutcome.Done, firstResult.Outcome);
        Assert.Equal(StepOutcome.Stale, secondResult!.Outcome);
        Assert.Equal(0, second.Calls);
        await using var scope = firstWorker.CreateAsyncScope();
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<XAgentDbContext>().AgentActivities.ToListAsync());
    }

    private async Task<ServiceProvider> Worker(IPostAgent? agent = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Storage:ConnectionString"] = $"Data Source={_databasePath}" })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddXAgentStorage(configuration);
        services.AddXAgentOrchestration(configuration);
        if (agent is not null)
        {
            services.AddSingleton(agent);
        }

        var provider = services.BuildServiceProvider();
        _providers.Add(provider);
        await provider.MigrateXAgentDatabaseAsync();
        return provider;
    }

    private static async Task SaveEnabledWriterAsync(IServiceProvider worker)
    {
        var writer = AgentDefinition.Create(AgentKind.Writer, "Автор", "промпт", TimeSpan.FromHours(1), null, TimeProvider.System);
        writer.Enable(TimeProvider.System);
        await using var scope = worker.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<XAgentDbContext>();
        db.Agents.Add(writer);
        await db.SaveChangesAsync();
    }

    private static async Task<Guid> SavedIdeaAsync(IServiceProvider worker)
    {
        var idea = Post.CreateIdea("тема", TimeProvider.System);
        await using var scope = worker.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<XAgentDbContext>();
        db.Posts.Add(idea);
        await db.SaveChangesAsync();
        return idea.Id;
    }

    private sealed class DraftingAgent(Func<Task>? meanwhile = null) : IPostAgent
    {
        public int Calls { get; private set; }

        public AgentKind Kind => AgentKind.Writer;

        public async Task RunAsync(AgentDefinition definition, Post post, CancellationToken cancellationToken)
        {
            Calls++;
            if (meanwhile is not null)
            {
                await meanwhile();
            }

            post.WriteDraft("черновик", "гипотеза", isPromo: false, TimeProvider.System);
        }
    }
}
