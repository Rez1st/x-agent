using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using XAgent.Core.Agents;
using XAgent.Core.Events;
using XAgent.Core.Orchestration;
using XAgent.Core.Posts;
using XAgent.Infrastructure.Persistence;

namespace XAgent.Infrastructure.Tests.Persistence;

public sealed class StorageTests : IDisposable
{
    private const string Url = "https://x.com/account/status/1234567890";

    // Odd tick count on purpose: the round trip must keep full precision.
    private static readonly DateTimeOffset Start =
        new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero).AddTicks(1_234_567);

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ManualTime _time = new(Start);

    public StorageTests()
    {
        _connection.Open();
        using var db = NewContext();
        db.Database.Migrate();
    }

    public void Dispose() => _connection.Dispose();

    [Fact]
    public void Migrations_match_the_model()
    {
        using var db = NewContext();

        Assert.False(db.Database.HasPendingModelChanges(), "Model changed: add a migration.");
    }

    [Fact]
    public void Post_round_trips_all_fields()
    {
        var post = Post.CreateIdea("ложные друзья переводчика", _time);
        _time.Advance();
        post.WriteDraft("текст черновика", "вопрос соберёт ответы", isPromo: true, _time);
        post.MarkReviewed(_time);
        post.Approve(_time);
        _time.Advance();
        post.MarkPublished(Url, "опубликованный текст", _time);
        Save(post);

        using var db = NewContext();
        var loaded = db.Posts.Single(p => p.Id == post.Id);

        Assert.Equal(PostStatus.Published, loaded.Status);
        Assert.Equal(post.Topic, loaded.Topic);
        Assert.Equal(post.DraftText, loaded.DraftText);
        Assert.Equal(post.Hypothesis, loaded.Hypothesis);
        Assert.True(loaded.IsPromo);
        Assert.Equal(post.PublishedText, loaded.PublishedText);
        Assert.Equal(new Uri(Url), loaded.PostUrl);
        Assert.Null(loaded.RejectionReason);
        Assert.Equal(post.PublishedAt!.Value.UtcTicks, loaded.PublishedAt!.Value.UtcTicks);
        Assert.Equal(post.CreatedAt.UtcTicks, loaded.CreatedAt.UtcTicks);
        Assert.Equal(post.UpdatedAt.UtcTicks, loaded.UpdatedAt.UtcTicks);
    }

    [Fact]
    public void Rejected_post_keeps_its_reason()
    {
        var post = Post.CreateIdea("тема", _time);
        post.WriteDraft("текст", "гипотеза", isPromo: false, _time);
        post.RejectByCritic("звучит как ИИ (M-001)", _time);
        Save(post);

        using var db = NewContext();
        var loaded = db.Posts.Single(p => p.Id == post.Id);

        Assert.Equal(PostStatus.RejectedByCritic, loaded.Status);
        Assert.Equal("звучит как ИИ (M-001)", loaded.RejectionReason);
        Assert.False(loaded.IsPromo);
        Assert.Null(loaded.PublishedAt);
    }

    [Fact]
    public void Status_change_after_load_is_saved()
    {
        var post = Post.CreateIdea("тема", _time);
        post.WriteDraft("текст", "гипотеза", isPromo: false, _time);
        Save(post);

        using (var db = NewContext())
        {
            var loaded = db.Posts.Single(p => p.Id == post.Id);
            _time.Advance();
            loaded.MarkReviewed(_time);
            db.SaveChanges();
        }

        using var check = NewContext();
        var reloaded = check.Posts.Single(p => p.Id == post.Id);
        Assert.Equal(PostStatus.Reviewed, reloaded.Status);
        Assert.Equal(_time.Now.UtcTicks, reloaded.UpdatedAt.UtcTicks);
    }

    [Fact]
    public void Status_is_stored_as_text()
    {
        var post = Post.CreateIdea("тема", _time);
        post.WriteDraft("текст", "гипотеза", isPromo: false, _time);
        Save(post);

        using var db = NewContext();
        var raw = db.Database.SqlQueryRaw<string>("SELECT \"Status\" AS \"Value\" FROM \"Posts\"").Single();

        Assert.Equal("Draft", raw);
    }

    [Fact]
    public void Posts_can_be_filtered_by_status_and_time()
    {
        var first = Post.CreateIdea("первая", _time);
        _time.Advance(TimeSpan.FromMinutes(10));
        var second = Post.CreateIdea("вторая", _time);
        var drafted = Post.CreateIdea("черновик", _time);
        drafted.WriteDraft("текст", "гипотеза", isPromo: false, _time);
        _time.Advance(TimeSpan.FromHours(2));
        var late = Post.CreateIdea("поздняя", _time);
        Save(first, second, drafted, late);

        var cutoff = Start.AddHours(1);
        using var db = NewContext();
        var found = db.Posts
            .Where(p => p.Status == PostStatus.Idea && p.CreatedAt < cutoff)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => p.Topic)
            .ToList();

        Assert.Equal(["вторая", "первая"], found);
    }

    [Fact]
    public void Active_posts_skip_finished_ones()
    {
        var idea = Post.CreateIdea("идея", _time);
        var reviewed = Post.CreateIdea("проверен", _time);
        reviewed.WriteDraft("текст", "гипотеза", isPromo: false, _time);
        reviewed.MarkReviewed(_time);
        var rejected = Post.CreateIdea("отклонён", _time);
        rejected.WriteDraft("текст", "гипотеза", isPromo: false, _time);
        rejected.RejectByCritic("причина", _time);
        Save(idea, reviewed, rejected);

        using var db = NewContext();
        var active = db.ActivePosts().Select(p => p.Topic).OrderBy(t => t).ToList();

        Assert.Equal(["идея", "проверен"], active);
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Status_counts_cover_every_status()
    {
        var reviewed = Post.CreateIdea("проверен", _time);
        reviewed.WriteDraft("текст", "гипотеза", isPromo: false, _time);
        reviewed.MarkReviewed(_time);
        Save(Post.CreateIdea("идея 1", _time), Post.CreateIdea("идея 2", _time), reviewed);

        using var db = NewContext();
        var counts = await db.StatusCountsAsync(CancellationToken.None);

        Assert.Equal(Enum.GetValues<PostStatus>(), counts.Select(count => count.Status));
        Assert.Equal(2, counts.Single(count => count.Status == PostStatus.Idea).Count);
        Assert.Equal(1, counts.Single(count => count.Status == PostStatus.Reviewed).Count);
        Assert.Equal(3, counts.Sum(count => count.Count));
    }

    [Fact]
    public void Agent_round_trips_all_fields()
    {
        var scout = AgentDefinition.Create(AgentKind.Scout, "Разведчик", "темы перевода", TimeSpan.FromMinutes(30), null, _time);
        var writer = AgentDefinition.Create(AgentKind.Writer, "Автор", "пиши коротко", TimeSpan.FromDays(7), "claude-opus-5-5", _time);
        _time.Advance();
        writer.Enable(_time);
        Save(scout, writer);

        using var db = NewContext();
        var loadedScout = db.Agents.Single(a => a.Id == scout.Id);
        var loadedWriter = db.Agents.Single(a => a.Id == writer.Id);

        Assert.Equal(AgentKind.Scout, loadedScout.Kind);
        Assert.Equal("Разведчик", loadedScout.Name);
        Assert.Equal("темы перевода", loadedScout.Prompt);
        Assert.Equal(TimeSpan.FromMinutes(30), loadedScout.RunEvery);
        Assert.Null(loadedScout.Model);
        Assert.False(loadedScout.IsEnabled);
        Assert.Equal(scout.CreatedAt.UtcTicks, loadedScout.CreatedAt.UtcTicks);

        Assert.Equal(AgentKind.Writer, loadedWriter.Kind);
        Assert.Equal(TimeSpan.FromDays(7), loadedWriter.RunEvery);
        Assert.Equal("claude-opus-5-5", loadedWriter.Model);
        Assert.True(loadedWriter.IsEnabled);
        Assert.Equal(writer.UpdatedAt.UtcTicks, loadedWriter.UpdatedAt.UtcTicks);
    }

    [Fact]
    public void Agent_kind_is_stored_as_text()
    {
        Save(AgentDefinition.Create(AgentKind.Critic, "Критик", "промпт", TimeSpan.FromHours(1), null, _time));

        using var db = NewContext();
        var raw = db.Database.SqlQueryRaw<string>("SELECT \"Kind\" AS \"Value\" FROM \"Agents\"").Single();

        Assert.Equal("Critic", raw);
    }

    [Fact]
    public void Duplicate_agent_name_is_rejected()
    {
        Save(AgentDefinition.Create(AgentKind.Writer, "Автор", "промпт", TimeSpan.FromHours(1), null, _time));

        using var db = NewContext();
        db.Agents.Add(AgentDefinition.Create(AgentKind.Critic, "Автор", "другой промпт", TimeSpan.FromHours(2), null, _time));

        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
    }

    [Fact]
    public void Agent_event_round_trips_with_text_columns()
    {
        var writer = AgentDefinition.Create(AgentKind.Writer, "Автор", "промпт", TimeSpan.FromHours(1), null, _time);
        var postId = Guid.NewGuid();
        var record = AgentEvent.Record(writer, StepOutcome.Done, _time, postId, PostStatus.Idea, PostStatus.Draft, "черновик готов");
        Save(record);

        using var db = NewContext();
        var loaded = db.AgentEvents.Single(e => e.Id == record.Id);
        var raw = db.Database.SqlQueryRaw<string>(
            "SELECT \"AgentKind\" || '/' || \"Outcome\" || '/' || \"FromStatus\" || '/' || \"ToStatus\" AS \"Value\" FROM \"AgentEvents\"").Single();

        Assert.Equal(record.OccurredAt.UtcTicks, loaded.OccurredAt.UtcTicks);
        Assert.Equal(writer.Id, loaded.AgentId);
        Assert.Equal("Автор", loaded.AgentName);
        Assert.Equal(postId, loaded.PostId);
        Assert.Equal(StepOutcome.Done, loaded.Outcome);
        Assert.Equal(PostStatus.Idea, loaded.FromStatus);
        Assert.Equal(PostStatus.Draft, loaded.ToStatus);
        Assert.Equal("черновик готов", loaded.Detail);
        Assert.Equal("Writer/Done/Idea/Draft", raw);
    }

    [Fact]
    public void Active_posts_come_longest_waiting_first()
    {
        var older = Post.CreateIdea("старая", _time);
        _time.Advance();
        var newer = Post.CreateIdea("новая", _time);
        _time.Advance();
        var moved = Post.CreateIdea("сдвинута", _time);
        Save(older, newer, moved);
        _time.Advance();
        using (var db = NewContext())
        {
            db.Posts.Single(post => post.Id == older.Id).WriteDraft("текст", "гипотеза", isPromo: false, _time);
            db.SaveChanges();
        }

        using var read = NewContext();
        var order = read.ActivePosts().Select(post => post.Topic).ToList();

        Assert.Equal(["новая", "сдвинута", "старая"], order);
    }

    [Fact]
    public void Post_version_grows_with_each_saved_change()
    {
        var post = Post.CreateIdea("тема", _time);
        Save(post);
        var afterInsert = VersionOf(post.Id);

        using (var db = NewContext())
        {
            db.Posts.Single(candidate => candidate.Id == post.Id).WriteDraft("текст", "гипотеза", isPromo: false, _time);
            db.SaveChanges();
        }

        using (var db = NewContext())
        {
            db.Posts.Single(candidate => candidate.Id == post.Id).MarkReviewed(_time);
            db.SaveChanges();
        }

        Assert.Equal(0, afterInsert);
        Assert.Equal(2, VersionOf(post.Id));
    }

    [Fact]
    public void Second_writer_of_the_same_post_gets_a_conflict()
    {
        var post = Post.CreateIdea("тема", _time);
        Save(post);
        using var first = NewContext();
        using var second = NewContext();
        var firstCopy = first.Posts.Single(candidate => candidate.Id == post.Id);
        var secondCopy = second.Posts.Single(candidate => candidate.Id == post.Id);

        firstCopy.WriteDraft("первый", "гипотеза", isPromo: false, _time);
        first.SaveChanges();
        secondCopy.WriteDraft("второй", "гипотеза", isPromo: false, _time);

        Assert.Throws<DbUpdateConcurrencyException>(() => second.SaveChanges());
        using var read = NewContext();
        Assert.Equal("первый", read.Posts.AsNoTracking().Single(candidate => candidate.Id == post.Id).DraftText);
    }

    private int VersionOf(Guid postId)
    {
        using var db = NewContext();
        return db.Posts.Where(post => post.Id == postId).Select(post => EF.Property<int>(post, XAgentDbContext.PostVersion)).Single();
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

        public void Advance() => Advance(TimeSpan.FromMinutes(5));

        public void Advance(TimeSpan by) => Now = Now.Add(by);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
