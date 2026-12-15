using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using XAgent.Core.Agents;
using XAgent.Core.Events;
using XAgent.Core.Notifications;
using XAgent.Core.Orchestration;
using XAgent.Core.Posts;
using XAgent.Infrastructure.Options;
using XAgent.Infrastructure.Orchestration;
using XAgent.Infrastructure.Persistence;

namespace XAgent.Infrastructure.Tests.Orchestration;

public sealed class AgentDispatcherTests : IDisposable
{
    private const string Url = "https://x.com/account/status/1234567890";

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ManualTime _time = new(new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero));
    private readonly List<IPostAgent> _agents = [];
    private readonly List<IScheduledAgent> _scheduled = [];
    private readonly FakeNotifier _notifier = new();
    private TimeSpan _stepTimeout = TimeSpan.FromMinutes(15);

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

    [Fact]
    public async Task Skipped_steps_do_not_use_up_the_step_limit()
    {
        AddAgent(AgentKind.Writer, Draft);
        AddDefinition(AgentKind.Writer, "Автор", enabled: false);
        var critic = AddAgent(AgentKind.Critic, (_, post) => post.MarkReviewed(_time));
        AddDefinition(AgentKind.Critic, "Критик", enabled: true);
        AddDefinition(AgentKind.Stats, "Статистик", enabled: true);
        var steps = new List<DueStep>
        {
            new(SavedIdea().Id, AgentKind.Writer),
            new(SavedIdea().Id, AgentKind.Writer),
            new(SavedDraft().Id, AgentKind.Stats),
        };
        var draft = SavedDraft();
        steps.Add(new DueStep(draft.Id, AgentKind.Critic));

        var results = await Dispatcher().RunAsync(steps, maxSteps: 1, CancellationToken.None);

        Assert.Equal(
            [StepOutcome.NoEnabledAgent, StepOutcome.NoEnabledAgent, StepOutcome.NotImplemented, StepOutcome.Done],
            results.Select(result => result.Outcome));
        Assert.Equal(1, critic.Calls);
        Assert.Equal(PostStatus.Reviewed, Load(draft.Id).Status);
    }

    [Fact]
    public async Task Done_run_is_journaled_with_the_post_move()
    {
        AddAgent(AgentKind.Writer, Draft);
        var writer = AddDefinition(AgentKind.Writer, "Автор", enabled: true);
        var idea = SavedIdea();

        await Dispatcher().RunStepAsync(new DueStep(idea.Id, AgentKind.Writer), CancellationToken.None);

        var record = Assert.Single(Events());
        Assert.Equal(writer.Id, record.AgentId);
        Assert.Equal("Автор", record.AgentName);
        Assert.Equal(idea.Id, record.PostId);
        Assert.Equal(StepOutcome.Done, record.Outcome);
        Assert.Equal(PostStatus.Idea, record.FromStatus);
        Assert.Equal(PostStatus.Draft, record.ToStatus);
        Assert.Equal(_time.Now, record.OccurredAt);
    }

    [Fact]
    public async Task Failed_run_is_journaled_without_its_changes()
    {
        AddAgent(AgentKind.Writer, (_, post) =>
        {
            post.WriteDraft("половина работы", "гипотеза", isPromo: false, _time);
            throw new InvalidOperationException("Claude недоступен");
        });
        AddDefinition(AgentKind.Writer, "Автор", enabled: true);
        var idea = SavedIdea();

        await Dispatcher().RunStepAsync(new DueStep(idea.Id, AgentKind.Writer), CancellationToken.None);

        var record = Assert.Single(Events());
        Assert.Equal(StepOutcome.Failed, record.Outcome);
        Assert.Equal("Claude недоступен", record.Detail);
        Assert.Equal(PostStatus.Idea, record.FromStatus);
        Assert.Null(record.ToStatus);
        Assert.Equal(PostStatus.Idea, Load(idea.Id).Status);
    }

    [Fact]
    public async Task Run_without_progress_is_journaled()
    {
        AddAgent(AgentKind.Writer, (_, _) => { });
        AddDefinition(AgentKind.Writer, "Автор", enabled: true);
        var idea = SavedIdea();

        await Dispatcher().RunStepAsync(new DueStep(idea.Id, AgentKind.Writer), CancellationToken.None);

        Assert.Equal(StepOutcome.NoProgress, Assert.Single(Events()).Outcome);
    }

    [Fact]
    public async Task Skips_are_not_journaled()
    {
        AddDefinition(AgentKind.Writer, "Автор", enabled: true);
        AddDefinition(AgentKind.Critic, "Критик", enabled: false);
        AddAgent(AgentKind.Critic, (_, post) => post.MarkReviewed(_time));
        var idea = SavedIdea();
        var other = SavedIdea();

        var results = await Dispatcher().RunAsync(
            [new DueStep(idea.Id, AgentKind.Writer), new DueStep(other.Id, AgentKind.Critic)],
            maxSteps: 5,
            CancellationToken.None);

        Assert.Equal([StepOutcome.NotImplemented, StepOutcome.NoEnabledAgent], results.Select(result => result.Outcome));
        Assert.Empty(Events());
    }

    [Fact]
    public async Task Scout_ideas_are_saved_with_the_journal_record()
    {
        var scout = AddScout((definition, time) =>
        [
            Post.CreateIdea($"{definition.Name}: ложные друзья переводчика", time),
            Post.CreateIdea($"{definition.Name}: мемы про машинный перевод", time)
        ]);
        var definition = AddDefinition(AgentKind.Scout, "Разведчик", enabled: true);

        var result = await Dispatcher().RunStepAsync(ScoutStep(definition), CancellationToken.None);

        Assert.Equal(StepOutcome.Done, result.Outcome);
        Assert.Equal(1, scout.Calls);
        Assert.Equal(
            ["Разведчик: ложные друзья переводчика", "Разведчик: мемы про машинный перевод"],
            Posts().Where(post => post.Status == PostStatus.Idea).Select(post => post.Topic).Order());
        var record = Assert.Single(Events());
        Assert.Equal(definition.Id, record.AgentId);
        Assert.Null(record.PostId);
        Assert.Equal("2 ideas", record.Detail);
    }

    [Fact]
    public async Task Scout_with_nothing_to_offer_is_still_a_run()
    {
        AddScout((_, _) => []);
        var definition = AddDefinition(AgentKind.Scout, "Разведчик", enabled: true);

        var result = await Dispatcher().RunStepAsync(ScoutStep(definition), CancellationToken.None);

        Assert.Equal(StepOutcome.Done, result.Outcome);
        Assert.Equal("0 ideas", Assert.Single(Events()).Detail);
        Assert.Empty(Posts());
    }

    [Fact]
    public async Task Scout_waits_for_its_interval()
    {
        var scout = AddScout((_, time) => [Post.CreateIdea("тема", time)]);
        var definition = AddDefinition(AgentKind.Scout, "Разведчик", enabled: true);

        var first = await Dispatcher().RunStepAsync(ScoutStep(definition), CancellationToken.None);
        _time.Advance(definition.RunEvery - TimeSpan.FromSeconds(1));
        var early = await Dispatcher().RunStepAsync(ScoutStep(definition), CancellationToken.None);
        _time.Advance(TimeSpan.FromSeconds(1));
        var onTime = await Dispatcher().RunStepAsync(ScoutStep(definition), CancellationToken.None);

        Assert.Equal([StepOutcome.Done, StepOutcome.Stale, StepOutcome.Done], new[] { first.Outcome, early.Outcome, onTime.Outcome });
        Assert.Equal(2, scout.Calls);
        Assert.Equal(2, Events().Count);
    }

    [Fact]
    public async Task Failed_scout_run_counts_as_a_run()
    {
        var scout = AddScout((_, _) => throw new HttpRequestException("RSS недоступен"));
        var definition = AddDefinition(AgentKind.Scout, "Разведчик", enabled: true);

        var failed = await Dispatcher().RunStepAsync(ScoutStep(definition), CancellationToken.None);
        var retry = await Dispatcher().RunStepAsync(ScoutStep(definition), CancellationToken.None);

        Assert.Equal(StepOutcome.Failed, failed.Outcome);
        Assert.Equal(StepOutcome.Stale, retry.Outcome);
        Assert.Equal(1, scout.Calls);
        Assert.Equal("RSS недоступен", Assert.Single(Events()).Detail);
    }

    [Fact]
    public async Task Scout_returning_non_ideas_saves_nothing()
    {
        AddScout((_, time) =>
        {
            var post = Post.CreateIdea("тема", time);
            post.WriteDraft("сразу черновик", "гипотеза", isPromo: false, time);
            return [post];
        });
        var definition = AddDefinition(AgentKind.Scout, "Разведчик", enabled: true);

        var result = await Dispatcher().RunStepAsync(ScoutStep(definition), CancellationToken.None);

        Assert.Equal(StepOutcome.Failed, result.Outcome);
        Assert.Empty(Posts());
        Assert.Equal(StepOutcome.Failed, Assert.Single(Events()).Outcome);
    }

    [Fact]
    public async Task Disabled_scout_is_not_run()
    {
        var scout = AddScout((_, time) => [Post.CreateIdea("тема", time)]);
        var definition = AddDefinition(AgentKind.Scout, "Разведчик", enabled: false);

        var result = await Dispatcher().RunStepAsync(ScoutStep(definition), CancellationToken.None);

        Assert.Equal(StepOutcome.NoEnabledAgent, result.Outcome);
        Assert.Equal(0, scout.Calls);
    }

    [Fact]
    public async Task Due_scheduled_steps_follow_the_journal()
    {
        AddScout((_, _) => []);
        var enabled = AddDefinition(AgentKind.Scout, "Разведчик", enabled: true);
        AddDefinition(AgentKind.Scout, "Разведчик выключенный", enabled: false);
        AddDefinition(AgentKind.Writer, "Автор", enabled: true);

        Assert.Equal([ScoutStep(enabled)], await DueScheduled());

        await Dispatcher().RunStepAsync(ScoutStep(enabled), CancellationToken.None);
        Assert.Empty(await DueScheduled());

        _time.Advance(enabled.RunEvery);
        Assert.Equal([ScoutStep(enabled)], await DueScheduled());
    }

    [Fact]
    public async Task Reviewed_draft_notifies_the_marketer_after_it_is_saved()
    {
        AddAgent(AgentKind.Critic, (_, post) => post.MarkReviewed(_time));
        AddDefinition(AgentKind.Critic, "Критик", enabled: true);
        var draft = SavedDraft();
        var journaledBeforeNotify = -1;
        _notifier.OnNotify = () => journaledBeforeNotify = Events().Count;

        var result = await Dispatcher().RunStepAsync(new DueStep(draft.Id, AgentKind.Critic), CancellationToken.None);

        Assert.Equal(StepOutcome.Done, result.Outcome);
        var notification = Assert.Single(_notifier.Sent);
        Assert.Equal(Recipient.Marketer, notification.Recipient);
        Assert.Equal(draft.Id, notification.PostId);
        Assert.Equal(1, journaledBeforeNotify);
    }

    [Fact]
    public async Task Draft_written_notifies_nobody()
    {
        AddAgent(AgentKind.Writer, Draft);
        AddDefinition(AgentKind.Writer, "Автор", enabled: true);
        var idea = SavedIdea();

        await Dispatcher().RunStepAsync(new DueStep(idea.Id, AgentKind.Writer), CancellationToken.None);

        Assert.Empty(_notifier.Sent);
    }

    [Fact]
    public async Task Only_the_first_failure_in_a_row_notifies_the_developer()
    {
        var fail = true;
        AddAgent(AgentKind.Writer, (_, _) =>
        {
            if (fail)
            {
                throw new InvalidOperationException("Claude недоступен");
            }
        });
        AddDefinition(AgentKind.Writer, "Автор", enabled: true);
        var idea = SavedIdea();
        var step = new DueStep(idea.Id, AgentKind.Writer);

        await Dispatcher().RunStepAsync(step, CancellationToken.None);
        _time.Advance(TimeSpan.FromMinutes(1));
        await Dispatcher().RunStepAsync(step, CancellationToken.None);
        var afterRepeat = _notifier.Sent.Count;
        _time.Advance(TimeSpan.FromMinutes(1));
        fail = false;
        await Dispatcher().RunStepAsync(step, CancellationToken.None);
        _time.Advance(TimeSpan.FromMinutes(1));
        fail = true;
        await Dispatcher().RunStepAsync(step, CancellationToken.None);

        Assert.Equal(1, afterRepeat);
        Assert.Equal(2, _notifier.Sent.Count);
        Assert.All(_notifier.Sent, notification =>
        {
            Assert.Equal(Recipient.Developer, notification.Recipient);
            Assert.Equal($"Writer «Автор» упал на посте {idea.Id}: Claude недоступен", notification.Text);
        });
    }

    [Fact]
    public async Task Broken_notifier_does_not_undo_the_step()
    {
        AddAgent(AgentKind.Critic, (_, post) => post.MarkReviewed(_time));
        AddDefinition(AgentKind.Critic, "Критик", enabled: true);
        var draft = SavedDraft();
        _notifier.OnNotify = () => throw new HttpRequestException("канал недоступен");

        var result = await Dispatcher().RunStepAsync(new DueStep(draft.Id, AgentKind.Critic), CancellationToken.None);

        Assert.Equal(StepOutcome.Done, result.Outcome);
        Assert.Equal(PostStatus.Reviewed, Load(draft.Id).Status);
        Assert.Equal(StepOutcome.Done, Assert.Single(Events()).Outcome);
    }

    [Fact]
    public async Task Skips_notify_nobody()
    {
        AddAgent(AgentKind.Critic, (_, post) => post.MarkReviewed(_time));
        AddDefinition(AgentKind.Critic, "Критик", enabled: false);
        var draft = SavedDraft();

        var result = await Dispatcher().RunStepAsync(new DueStep(draft.Id, AgentKind.Critic), CancellationToken.None);

        Assert.Equal(StepOutcome.NoEnabledAgent, result.Outcome);
        Assert.Empty(_notifier.Sent);
    }

    [Fact]
    public async Task Failed_scout_notifies_the_developer()
    {
        AddScout((_, _) => throw new HttpRequestException("RSS недоступен"));
        var definition = AddDefinition(AgentKind.Scout, "Разведчик", enabled: true);

        await Dispatcher().RunStepAsync(ScoutStep(definition), CancellationToken.None);

        var notification = Assert.Single(_notifier.Sent);
        Assert.Equal(Recipient.Developer, notification.Recipient);
        Assert.Null(notification.PostId);
        Assert.Equal("Scout «Разведчик» упал: RSS недоступен", notification.Text);
    }

    [Fact]
    public async Task Run_histories_count_failures_per_post()
    {
        Post? failing = null;
        AddAgent(AgentKind.Writer, (_, post) =>
        {
            if (post.Id == failing!.Id)
            {
                throw new InvalidOperationException("Claude недоступен");
            }
        });
        AddDefinition(AgentKind.Writer, "Автор", enabled: true);
        failing = SavedIdea();
        var idle = SavedIdea();
        var untouched = SavedIdea();
        var start = _time.Now;

        await Dispatcher().RunAsync([new DueStep(failing.Id, AgentKind.Writer), new DueStep(idle.Id, AgentKind.Writer)], 5, CancellationToken.None);
        _time.Advance(TimeSpan.FromMinutes(5));
        await Dispatcher().RunStepAsync(new DueStep(failing.Id, AgentKind.Writer), CancellationToken.None);

        using var db = NewContext();
        var histories = await db.RunHistoriesAsync([failing.Id, idle.Id, untouched.Id], CancellationToken.None);

        Assert.Equal(new RunHistory(_time.Now, 2), histories[failing.Id]);
        Assert.Equal(new RunHistory(start, 1), histories[idle.Id]);
        Assert.False(histories.ContainsKey(untouched.Id));
    }

    [Fact]
    public async Task Success_resets_the_post_history()
    {
        var fail = true;
        AddAgent(AgentKind.Writer, (_, post) =>
        {
            if (fail)
            {
                throw new InvalidOperationException("Claude недоступен");
            }

            Draft(null!, post);
        });
        AddDefinition(AgentKind.Writer, "Автор", enabled: true);
        var idea = SavedIdea();

        await Dispatcher().RunStepAsync(new DueStep(idea.Id, AgentKind.Writer), CancellationToken.None);
        _time.Advance(TimeSpan.FromMinutes(5));
        fail = false;
        await Dispatcher().RunStepAsync(new DueStep(idea.Id, AgentKind.Writer), CancellationToken.None);

        using var db = NewContext();
        var histories = await db.RunHistoriesAsync([idea.Id], CancellationToken.None);

        Assert.Equal(new RunHistory(_time.Now, 0), histories[idea.Id]);
    }

    [Fact]
    public async Task Failing_scout_waits_for_its_retry_pause()
    {
        AddScout((_, _) => throw new HttpRequestException("RSS недоступен"));
        var definition = AddDefinition(AgentKind.Scout, "Разведчик", enabled: true, runEvery: TimeSpan.FromMinutes(1));
        for (var run = 0; run < 3; run++)
        {
            await Dispatcher().RunStepAsync(ScoutStep(definition), CancellationToken.None);
            _time.Advance(TimeSpan.FromMinutes(1));
        }

        // Last run was 1 minute ago; 3 failures in a row mean a 20-minute pause.
        _time.Advance(TimeSpan.FromMinutes(18));
        var beforePause = await DueScheduled();
        _time.Advance(TimeSpan.FromMinutes(1));
        var afterPause = await DueScheduled();

        Assert.Equal(3, Events().Count);
        Assert.Empty(beforePause);
        Assert.Equal([ScoutStep(definition)], afterPause);
    }

    [Fact]
    public async Task Agent_whose_post_changed_meanwhile_saves_nothing()
    {
        AddAgent(AgentKind.Critic, (_, post) =>
        {
            using (var other = NewContext())
            {
                other.Posts.Single(candidate => candidate.Id == post.Id).RejectByCritic("другой воркер успел первым", _time);
                other.SaveChanges();
            }

            post.MarkReviewed(_time);
        });
        AddDefinition(AgentKind.Critic, "Критик", enabled: true);
        var draft = SavedDraft();

        var result = await Dispatcher().RunStepAsync(new DueStep(draft.Id, AgentKind.Critic), CancellationToken.None);

        Assert.Equal(StepOutcome.Stale, result.Outcome);
        var saved = Load(draft.Id);
        Assert.Equal(PostStatus.RejectedByCritic, saved.Status);
        Assert.Equal("другой воркер успел первым", saved.RejectionReason);
        Assert.Empty(Events());
        Assert.Empty(_notifier.Sent);
    }

    [Fact]
    public async Task Running_agent_is_visible_from_another_context()
    {
        List<AgentActivity> seenDuringRun = [];
        AddAgent(AgentKind.Writer, (definition, post) =>
        {
            seenDuringRun = Activities();
            Draft(definition, post);
        });
        var writer = AddDefinition(AgentKind.Writer, "Автор", enabled: true);
        var idea = SavedIdea();

        await Dispatcher().RunStepAsync(new DueStep(idea.Id, AgentKind.Writer), CancellationToken.None);

        var activity = Assert.Single(seenDuringRun);
        Assert.Equal(writer.Id, activity.AgentId);
        Assert.Equal(idea.Id, activity.PostId);
        Assert.Equal(_time.Now, activity.StartedAt);
        Assert.Equal(_time.Now + _stepTimeout + TimeSpan.FromMinutes(1), activity.ExpiresAt);
        Assert.Empty(Activities());
    }

    [Fact]
    public async Task Expired_mark_of_a_crashed_run_is_replaced()
    {
        var writer = AddAgent(AgentKind.Writer, Draft);
        var definition = AddDefinition(AgentKind.Writer, "Автор", enabled: true);
        var idea = SavedIdea();
        Save(AgentActivity.Start(definition, Guid.NewGuid(), TimeSpan.FromMinutes(16), _time));
        _time.Advance(TimeSpan.FromMinutes(16));

        var result = await Dispatcher().RunStepAsync(new DueStep(idea.Id, AgentKind.Writer), CancellationToken.None);

        Assert.Equal(StepOutcome.Done, result.Outcome);
        Assert.Equal(1, writer.Calls);
        Assert.Empty(Activities());
    }

    [Fact]
    public async Task Run_removes_only_its_own_mark()
    {
        AgentActivity? other = null;
        AddAgent(AgentKind.Writer, (definition, post) =>
        {
            // Another Worker took over meanwhile, as after an expired mark.
            using (var db = NewContext())
            {
                db.AgentActivities.ExecuteDelete();
                other = AgentActivity.Start(definition, null, TimeSpan.FromMinutes(16), _time);
                db.AgentActivities.Add(other);
                db.SaveChanges();
            }

            Draft(definition, post);
        });
        AddDefinition(AgentKind.Writer, "Автор", enabled: true);
        var idea = SavedIdea();

        await Dispatcher().RunStepAsync(new DueStep(idea.Id, AgentKind.Writer), CancellationToken.None);

        Assert.Equal(other!.RunId, Assert.Single(Activities()).RunId);
    }

    [Fact]
    public async Task Running_mark_is_cleared_after_failure_and_no_progress()
    {
        Post? failing = null;
        AddAgent(AgentKind.Writer, (_, post) =>
        {
            if (post.Id == failing!.Id)
            {
                throw new InvalidOperationException("Claude недоступен");
            }
        });
        AddDefinition(AgentKind.Writer, "Автор", enabled: true);
        failing = SavedIdea();
        var idle = SavedIdea();

        var results = await Dispatcher().RunAsync(
            [new DueStep(failing.Id, AgentKind.Writer), new DueStep(idle.Id, AgentKind.Writer)], 5, CancellationToken.None);

        Assert.Equal([StepOutcome.Failed, StepOutcome.NoProgress], results.Select(result => result.Outcome));
        Assert.Empty(Activities());
    }

    [Fact]
    public async Task Agent_running_elsewhere_is_not_started_twice()
    {
        var writer = AddAgent(AgentKind.Writer, Draft);
        var definition = AddDefinition(AgentKind.Writer, "Автор", enabled: true);
        var idea = SavedIdea();
        Save(AgentActivity.Start(definition, Guid.NewGuid(), TimeSpan.FromMinutes(16), _time));

        var result = await Dispatcher().RunStepAsync(new DueStep(idea.Id, AgentKind.Writer), CancellationToken.None);

        Assert.Equal(StepOutcome.Stale, result.Outcome);
        Assert.Equal(0, writer.Calls);
        Assert.Single(Activities());
        Assert.Equal(PostStatus.Idea, Load(idea.Id).Status);
    }

    [Fact]
    public async Task Running_scout_is_marked_without_a_post()
    {
        List<AgentActivity> seenDuringRun = [];
        AddScout((_, _) =>
        {
            seenDuringRun = Activities();
            return [];
        });
        var definition = AddDefinition(AgentKind.Scout, "Разведчик", enabled: true);

        await Dispatcher().RunStepAsync(ScoutStep(definition), CancellationToken.None);

        var activity = Assert.Single(seenDuringRun);
        Assert.Equal(definition.Id, activity.AgentId);
        Assert.Null(activity.PostId);
        Assert.Empty(Activities());
    }

    [Fact]
    public async Task Hung_agent_times_out_and_the_run_is_journaled_as_failed()
    {
        _stepTimeout = TimeSpan.FromMilliseconds(100);
        _agents.Add(new HangingAgent(AgentKind.Writer));
        AddDefinition(AgentKind.Writer, "Автор", enabled: true);
        var idea = SavedIdea();

        var result = await Dispatcher().RunStepAsync(new DueStep(idea.Id, AgentKind.Writer), CancellationToken.None);

        Assert.Equal(StepOutcome.Failed, result.Outcome);
        Assert.Equal("Timed out after 00:00:00.1000000", result.Error);
        var record = Assert.Single(Events());
        Assert.Equal("Timed out after 00:00:00.1000000", record.Detail);
        Assert.Empty(Activities());
        Assert.Equal(PostStatus.Idea, Load(idea.Id).Status);
    }

    [Fact]
    public async Task Shutdown_during_a_run_journals_nothing_and_clears_the_mark()
    {
        using var shutdown = new CancellationTokenSource();
        _agents.Add(new HangingAgent(AgentKind.Writer, started: shutdown.Cancel));
        AddDefinition(AgentKind.Writer, "Автор", enabled: true);
        var idea = SavedIdea();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Dispatcher().RunStepAsync(new DueStep(idea.Id, AgentKind.Writer), shutdown.Token));

        Assert.Empty(Events());
        Assert.Empty(Activities());
        Assert.Equal(PostStatus.Idea, Load(idea.Id).Status);
    }

    [Fact]
    public async Task Finished_work_is_saved_even_if_shutdown_starts_right_after()
    {
        using var shutdown = new CancellationTokenSource();
        AddAgent(AgentKind.Writer, (definition, post) =>
        {
            Draft(definition, post);
            shutdown.Cancel();
        });
        AddDefinition(AgentKind.Writer, "Автор", enabled: true);
        var idea = SavedIdea();

        var result = await Dispatcher().RunStepAsync(new DueStep(idea.Id, AgentKind.Writer), shutdown.Token);

        Assert.Equal(StepOutcome.Done, result.Outcome);
        Assert.Equal(PostStatus.Draft, Load(idea.Id).Status);
        Assert.Equal(StepOutcome.Done, Assert.Single(Events()).Outcome);
    }

    private List<AgentActivity> Activities()
    {
        using var db = NewContext();
        return db.AgentActivities.AsNoTracking().ToList();
    }

    private static DueStep ScoutStep(AgentDefinition definition) => new(null, AgentKind.Scout, definition.Id);

    private async Task<IReadOnlyList<DueStep>> DueScheduled()
    {
        using var db = NewContext();
        return await db.DueScheduledStepsAsync(_time.Now, RetryPolicy.Default, CancellationToken.None);
    }

    private FakeScout AddScout(Func<AgentDefinition, TimeProvider, IReadOnlyList<Post>> run)
    {
        var scout = new FakeScout(run, _time);
        _scheduled.Add(scout);
        return scout;
    }

    private List<AgentEvent> Events()
    {
        using var db = NewContext();
        return db.AgentEvents.AsNoTracking().ToList();
    }

    private List<Post> Posts()
    {
        using var db = NewContext();
        return db.Posts.AsNoTracking().ToList();
    }

    private void Draft(AgentDefinition definition, Post post) =>
        post.WriteDraft("черновик", "гипотеза", isPromo: false, _time);

    private FakeAgent AddAgent(AgentKind kind, Action<AgentDefinition, Post> action)
    {
        var agent = new FakeAgent(kind, action);
        _agents.Add(agent);
        return agent;
    }

    private AgentDefinition AddDefinition(AgentKind kind, string name, bool enabled, TimeSpan? runEvery = null)
    {
        var definition = AgentDefinition.Create(kind, name, $"промпт {name}", runEvery ?? TimeSpan.FromHours(1), null, _time);
        if (enabled)
        {
            definition.Enable(_time);
        }

        Save(definition);
        return definition;
    }

    private Post SavedIdea()
    {
        var idea = Post.CreateIdea("тема", _time);
        Save(idea);
        return idea;
    }

    private Post SavedDraft()
    {
        var draft = Post.CreateIdea("тема", _time);
        draft.WriteDraft("черновик", "гипотеза", isPromo: false, _time);
        Save(draft);
        return draft;
    }

    private AgentDispatcher Dispatcher()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_time);
        services.AddSingleton<INotifier>(_notifier);
        services.Configure<AgentRunOptions>(options => options.StepTimeout = _stepTimeout);
        services.AddDbContext<XAgentDbContext>(options => options.UseSqlite(_connection));
        foreach (var agent in _agents)
        {
            services.AddSingleton(agent);
        }

        foreach (var scout in _scheduled)
        {
            services.AddSingleton(scout);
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

    // Waits until its token is cancelled, like a Claude call that never answers.
    private sealed class HangingAgent(AgentKind kind, Action? started = null) : IPostAgent
    {
        public AgentKind Kind { get; } = kind;

        public async Task RunAsync(AgentDefinition definition, Post post, CancellationToken cancellationToken)
        {
            started?.Invoke();
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }
    }

    private sealed class FakeScout(Func<AgentDefinition, TimeProvider, IReadOnlyList<Post>> run, TimeProvider time) : IScheduledAgent
    {
        public int Calls { get; private set; }

        public AgentKind Kind => AgentKind.Scout;

        public Task<IReadOnlyList<Post>> RunAsync(AgentDefinition definition, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(run(definition, time));
        }
    }

    private sealed class FakeNotifier : INotifier
    {
        public List<Notification> Sent { get; } = [];

        public Action? OnNotify { get; set; }

        public Task NotifyAsync(Notification notification, CancellationToken cancellationToken)
        {
            OnNotify?.Invoke();
            Sent.Add(notification);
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
