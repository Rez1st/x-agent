using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using XAgent.Core.Agents;
using XAgent.Core.Orchestration;
using XAgent.Core.Posts;
using XAgent.Infrastructure.Orchestration;
using XAgent.Infrastructure.Persistence;

namespace XAgent.Infrastructure.Tests.Orchestration;

public sealed class AgentDispatcherTests : IDisposable
{
    private const string Url = "https://x.com/account/status/1234567890";

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ManualTime _time = new(new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero));
    private readonly List<IPostAgent> _agents = [];

    public AgentDispatcherTests()
    {
        _connection.Open();
        using var db = NewContext();
        db.Database.Migrate();
    }

    public void Dispose() => _connection.Dispose();

    [Fact]
    public async Task Enabled_agent_moves_post_and_it_is_saved()
    {
        var writer = AddAgent(AgentKind.Writer, (definition, post) =>
            post.WriteDraft($"черновик по промпту «{definition.Prompt}»", "гипотеза", isPromo: false, _time));
        AddDefinition(AgentKind.Writer, "Автор", enabled: true);
        var idea = SavedIdea();

        var result = await Dispatcher().RunStepAsync(new DueStep(idea.Id, AgentKind.Writer), CancellationToken.None);

        Assert.Equal(StepOutcome.Done, result.Outcome);
        Assert.Equal(1, writer.Calls);
        var saved = Load(idea.Id);
        Assert.Equal(PostStatus.Draft, saved.Status);
        Assert.Equal("черновик по промпту «промпт Автор»", saved.DraftText);
    }

    [Fact]
    public async Task Disabled_agent_is_not_run()
    {
        var writer = AddAgent(AgentKind.Writer, Draft);
        AddDefinition(AgentKind.Writer, "Автор", enabled: false);
        var idea = SavedIdea();

        var result = await Dispatcher().RunStepAsync(new DueStep(idea.Id, AgentKind.Writer), CancellationToken.None);

        Assert.Equal(StepOutcome.NoEnabledAgent, result.Outcome);
        Assert.Equal(0, writer.Calls);
        Assert.Equal(PostStatus.Idea, Load(idea.Id).Status);
    }

    [Fact]
    public async Task Missing_definition_is_not_run()
    {
        var writer = AddAgent(AgentKind.Writer, Draft);
        var idea = SavedIdea();

        var result = await Dispatcher().RunStepAsync(new DueStep(idea.Id, AgentKind.Writer), CancellationToken.None);

        Assert.Equal(StepOutcome.NoEnabledAgent, result.Outcome);
        Assert.Equal(0, writer.Calls);
    }

    [Fact]
    public async Task Missing_implementation_is_reported()
    {
        AddDefinition(AgentKind.Writer, "Автор", enabled: true);
        var idea = SavedIdea();

        var result = await Dispatcher().RunStepAsync(new DueStep(idea.Id, AgentKind.Writer), CancellationToken.None);

        Assert.Equal(StepOutcome.NotImplemented, result.Outcome);
        Assert.Equal(PostStatus.Idea, Load(idea.Id).Status);
    }

    [Fact]
    public async Task Failure_saves_nothing()
    {
        AddAgent(AgentKind.Writer, (_, post) =>
        {
            post.WriteDraft("половина работы", "гипотеза", isPromo: false, _time);
            throw new InvalidOperationException("Claude недоступен");
        });
        AddDefinition(AgentKind.Writer, "Автор", enabled: true);
        var idea = SavedIdea();

        var result = await Dispatcher().RunStepAsync(new DueStep(idea.Id, AgentKind.Writer), CancellationToken.None);

        Assert.Equal(StepOutcome.Failed, result.Outcome);
        Assert.Equal("Claude недоступен", result.Error);
        var saved = Load(idea.Id);
        Assert.Equal(PostStatus.Idea, saved.Status);
        Assert.Null(saved.DraftText);
    }

    [Fact]
    public async Task Agent_that_moves_nothing_is_reported()
    {
        AddAgent(AgentKind.Writer, (_, _) => { });
        AddDefinition(AgentKind.Writer, "Автор", enabled: true);
        var idea = SavedIdea();

        var result = await Dispatcher().RunStepAsync(new DueStep(idea.Id, AgentKind.Writer), CancellationToken.None);

        Assert.Equal(StepOutcome.NoProgress, result.Outcome);
        Assert.Equal(PostStatus.Idea, Load(idea.Id).Status);
    }

    [Fact]
    public async Task Post_that_moved_on_is_skipped()
    {
        var writer = AddAgent(AgentKind.Writer, Draft);
        AddDefinition(AgentKind.Writer, "Автор", enabled: true);
        var idea = SavedIdea();
        var step = new DueStep(idea.Id, AgentKind.Writer);
        using (var db = NewContext())
        {
            db.Posts.Single(p => p.Id == idea.Id).WriteDraft("кто-то успел раньше", "гипотеза", isPromo: false, _time);
            db.SaveChanges();
        }

        var result = await Dispatcher().RunStepAsync(step, CancellationToken.None);

        Assert.Equal(StepOutcome.Stale, result.Outcome);
        Assert.Equal(0, writer.Calls);
        Assert.Equal("кто-то успел раньше", Load(idea.Id).DraftText);
    }

    [Fact]
    public async Task Measurement_before_its_time_is_skipped()
    {
        var stats = AddAgent(AgentKind.Stats, (_, post) => post.AdvanceMeasurement(_time));
        AddDefinition(AgentKind.Stats, "Статистик", enabled: true);
        var post = Post.CreateIdea("тема", _time);
        post.WriteDraft("текст", "гипотеза", isPromo: false, _time);
        post.MarkReviewed(_time);
        post.Approve(_time);
        post.MarkPublished(Url, "текст", _time);
        Save(post);
        _time.Advance(TimeSpan.FromMinutes(59));

        var early = await Dispatcher().RunStepAsync(new DueStep(post.Id, AgentKind.Stats), CancellationToken.None);
        _time.Advance(TimeSpan.FromMinutes(1));
        var onTime = await Dispatcher().RunStepAsync(new DueStep(post.Id, AgentKind.Stats), CancellationToken.None);

        Assert.Equal(StepOutcome.Stale, early.Outcome);
        Assert.Equal(StepOutcome.Done, onTime.Outcome);
        Assert.Equal(1, stats.Calls);
        Assert.Equal(PostStatus.Measured1h, Load(post.Id).Status);
    }

    [Fact]
    public async Task Oldest_enabled_definition_is_used()
    {
        string? usedName = null;
        AddAgent(AgentKind.Writer, (definition, post) =>
        {
            usedName = definition.Name;
            Draft(definition, post);
        });
        AddDefinition(AgentKind.Writer, "Автор старший", enabled: true);
        _time.Advance(TimeSpan.FromMinutes(1));
        AddDefinition(AgentKind.Writer, "Автор младший", enabled: true);
        var idea = SavedIdea();

        await Dispatcher().RunStepAsync(new DueStep(idea.Id, AgentKind.Writer), CancellationToken.None);

        Assert.Equal("Автор старший", usedName);
    }

    [Fact]
    public async Task Step_limit_is_respected()
    {
        var writer = AddAgent(AgentKind.Writer, Draft);
        AddDefinition(AgentKind.Writer, "Автор", enabled: true);
        var ideas = new[] { SavedIdea(), SavedIdea(), SavedIdea() };
        var steps = ideas.Select(idea => new DueStep(idea.Id, AgentKind.Writer)).ToList();

        var results = await Dispatcher().RunAsync(steps, maxSteps: 2, CancellationToken.None);

        Assert.Equal(2, results.Count);
        Assert.All(results, result => Assert.Equal(StepOutcome.Done, result.Outcome));
        Assert.Equal(2, writer.Calls);
        Assert.Equal(PostStatus.Idea, Load(ideas[2].Id).Status);
    }

    private void Draft(AgentDefinition definition, Post post) =>
        post.WriteDraft("черновик", "гипотеза", isPromo: false, _time);

    private FakeAgent AddAgent(AgentKind kind, Action<AgentDefinition, Post> action)
    {
        var agent = new FakeAgent(kind, action);
        _agents.Add(agent);
        return agent;
    }

    private void AddDefinition(AgentKind kind, string name, bool enabled)
    {
        var definition = AgentDefinition.Create(kind, name, $"промпт {name}", TimeSpan.FromHours(1), null, _time);
        if (enabled)
        {
            definition.Enable(_time);
        }

        Save(definition);
    }

    private Post SavedIdea()
    {
        var idea = Post.CreateIdea("тема", _time);
        Save(idea);
        return idea;
    }

    private AgentDispatcher Dispatcher()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_time);
        services.AddDbContext<XAgentDbContext>(options => options.UseSqlite(_connection));
        foreach (var agent in _agents)
        {
            services.AddSingleton(agent);
        }

        services.AddSingleton<AgentDispatcher>();
        return services.BuildServiceProvider().GetRequiredService<AgentDispatcher>();
    }

    private XAgentDbContext NewContext() =>
        new(new DbContextOptionsBuilder<XAgentDbContext>().UseSqlite(_connection).Options);

    private void Save(params object[] entities)
    {
        using var db = NewContext();
        db.AddRange(entities);
        db.SaveChanges();
    }

    private Post Load(Guid id)
    {
        using var db = NewContext();
        return db.Posts.AsNoTracking().Single(post => post.Id == id);
    }

    private sealed class FakeAgent(AgentKind kind, Action<AgentDefinition, Post> action) : IPostAgent
    {
        public int Calls { get; private set; }

        public AgentKind Kind { get; } = kind;

        public Task RunAsync(AgentDefinition definition, Post post, CancellationToken cancellationToken)
        {
            Calls++;
            action(definition, post);
            return Task.CompletedTask;
        }
    }

    private sealed class ManualTime(DateTimeOffset start) : TimeProvider
    {
        public DateTimeOffset Now { get; private set; } = start;

        public void Advance(TimeSpan by) => Now = Now.Add(by);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
