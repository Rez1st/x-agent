using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using XAgent.Core.Agents;
using XAgent.Core.Events;
using XAgent.Core.Orchestration;
using XAgent.Core.Posts;
using XAgent.Infrastructure.Persistence;

namespace XAgent.Infrastructure.Tests.Persistence;

public sealed class AgentOfficeQueriesTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ManualTime _time = new(new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero));

    public AgentOfficeQueriesTests()
    {
        _connection.Open();
        using var db = NewContext();
        db.Database.Migrate();
    }

    public void Dispose() => _connection.Dispose();

    [Fact]
    public async Task No_agents_means_an_empty_office()
    {
        Assert.Empty(await Cards());
    }

    [Fact]
    public async Task Cards_show_state_and_last_run_of_each_agent()
    {
        var writer = Agent(AgentKind.Writer, "Автор", enabled: true);
        var critic = Agent(AgentKind.Critic, "Критик", enabled: false);
        var scout = Agent(AgentKind.Scout, "Разведчик", enabled: true);
        var postId = Guid.NewGuid();
        var done = AgentEvent.Record(writer, StepOutcome.Done, _time, Guid.NewGuid(), PostStatus.Idea, PostStatus.Draft);
        _time.Advance(TimeSpan.FromMinutes(5));
        var failed = AgentEvent.Record(writer, StepOutcome.Failed, _time, postId, PostStatus.Idea, detail: "Claude недоступен");
        var scoutRun = AgentEvent.Record(scout, StepOutcome.Done, _time, detail: "3 ideas");
        _time.Advance(TimeSpan.FromMinutes(1));
        var working = AgentActivity.Start(scout, null, TimeSpan.FromMinutes(16), _time);
        Save(writer, critic, scout, done, failed, scoutRun, working);

        var cards = await Cards();

        Assert.Equal(["Разведчик", "Автор", "Критик"], cards.Select(card => card.Name));

        var scoutCard = cards[0];
        Assert.Equal(AgentState.Working, scoutCard.State);
        Assert.Equal(_time.Now, scoutCard.WorkingSince);
        Assert.Null(scoutCard.WorkingOnPostId);
        Assert.Equal("3 ideas", scoutCard.LastRun!.Detail);

        var writerCard = cards[1];
        Assert.Equal(AgentState.Error, writerCard.State);
        Assert.True(writerCard.Enabled);
        Assert.Null(writerCard.WorkingSince);
        Assert.Equal(new AgentLastRun(failed.OccurredAt, StepOutcome.Failed, postId, PostStatus.Idea, null, "Claude недоступен"), writerCard.LastRun);

        var criticCard = cards[2];
        Assert.Equal(AgentState.Disabled, criticCard.State);
        Assert.False(criticCard.Enabled);
        Assert.Null(criticCard.LastRun);
    }

    [Fact]
    public async Task Last_run_is_the_newest_of_that_agent_only()
    {
        var first = Agent(AgentKind.Writer, "Автор 1", enabled: true);
        var second = Agent(AgentKind.Writer, "Автор 2", enabled: true);
        var records = new List<object> { first, second };
        for (var run = 0; run < 3; run++)
        {
            records.Add(AgentEvent.Record(first, StepOutcome.Failed, _time, detail: $"ошибка {run}"));
            _time.Advance(TimeSpan.FromMinutes(1));
        }

        records.Add(AgentEvent.Record(first, StepOutcome.Done, _time, Guid.NewGuid(), PostStatus.Idea, PostStatus.Draft));
        _time.Advance(TimeSpan.FromMinutes(1));
        records.Add(AgentEvent.Record(second, StepOutcome.Failed, _time, detail: "чужая ошибка"));
        Save([.. records]);

        var cards = await Cards();

        Assert.Equal(AgentState.Idle, cards[0].State);
        Assert.Equal(StepOutcome.Done, cards[0].LastRun!.Outcome);
        Assert.Equal(AgentState.Error, cards[1].State);
        Assert.Equal("чужая ошибка", cards[1].LastRun!.Detail);
    }

    [Fact]
    public async Task Expired_mark_is_not_shown_as_working()
    {
        var writer = Agent(AgentKind.Writer, "Автор", enabled: true);
        Save(writer, AgentActivity.Start(writer, Guid.NewGuid(), TimeSpan.FromMinutes(16), _time));
        _time.Advance(TimeSpan.FromMinutes(16));

        var card = Assert.Single(await Cards());

        Assert.Equal(AgentState.Idle, card.State);
        Assert.Null(card.WorkingSince);
        Assert.Null(card.WorkingOnPostId);
    }

    private AgentDefinition Agent(AgentKind kind, string name, bool enabled)
    {
        var agent = AgentDefinition.Create(kind, name, "промпт", TimeSpan.FromHours(1), null, _time);
        if (enabled)
        {
            agent.Enable(_time);
        }

        return agent;
    }

    private async Task<IReadOnlyList<AgentCard>> Cards()
    {
        using var db = NewContext();
        return await db.AgentCardsAsync(_time.Now, CancellationToken.None);
    }

    private XAgentDbContext NewContext() =>
        new(new DbContextOptionsBuilder<XAgentDbContext>().UseSqlite(_connection).Options);

    private void Save(params object[] entities)
    {
        using var db = NewContext();
        db.AddRange(entities);
        db.SaveChanges();
    }

    private sealed class ManualTime(DateTimeOffset start) : TimeProvider
    {
        public DateTimeOffset Now { get; private set; } = start;

        public void Advance(TimeSpan by) => Now = Now.Add(by);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
