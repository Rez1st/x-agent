using XAgent.Core.Agents;

namespace XAgent.Core.Tests.Agents;

public class AgentDefinitionTests
{
    private static readonly TimeSpan HalfHour = TimeSpan.FromMinutes(30);

    private readonly ManualTime _time = new(new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Create_sets_fields_and_starts_disabled()
    {
        var agent = AgentDefinition.Create(AgentKind.Scout, "  Разведчик  ", " темы перевода ", HalfHour, " claude-opus-5-5 ", _time);

        Assert.NotEqual(Guid.Empty, agent.Id);
        Assert.Equal(AgentKind.Scout, agent.Kind);
        Assert.Equal("Разведчик", agent.Name);
        Assert.Equal("темы перевода", agent.Prompt);
        Assert.Equal(HalfHour, agent.RunEvery);
        Assert.Equal("claude-opus-5-5", agent.Model);
        Assert.False(agent.IsEnabled);
        Assert.Equal(_time.Now, agent.CreatedAt);
        Assert.Equal(_time.Now, agent.UpdatedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_model_means_default_from_config(string? model)
    {
        var agent = AgentDefinition.Create(AgentKind.Stats, "Статистик", "снимать метрики", HalfHour, model, _time);

        Assert.Null(agent.Model);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Name_is_required(string name)
    {
        Assert.Throws<ArgumentException>(() => AgentDefinition.Create(AgentKind.Writer, name, "промпт", HalfHour, null, _time));
    }

    [Fact]
    public void Name_has_a_length_limit()
    {
        var atLimit = new string('а', AgentDefinition.MaxNameLength);
        var tooLong = new string('а', AgentDefinition.MaxNameLength + 1);

        Assert.Equal(atLimit, AgentDefinition.Create(AgentKind.Writer, atLimit, "промпт", HalfHour, null, _time).Name);
        Assert.Throws<ArgumentException>(() => AgentDefinition.Create(AgentKind.Writer, tooLong, "промпт", HalfHour, null, _time));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Prompt_is_required(string prompt)
    {
        Assert.Throws<ArgumentException>(() => AgentDefinition.Create(AgentKind.Critic, "Критик", prompt, HalfHour, null, _time));
    }

    [Theory]
    [InlineData(59)]
    [InlineData(0)]
    [InlineData(-60)]
    [InlineData(7 * 24 * 3600 + 1)]
    public void Run_interval_outside_limits_is_rejected(int seconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            AgentDefinition.Create(AgentKind.Adapter, "Адаптер", "промпт", TimeSpan.FromSeconds(seconds), null, _time));
    }

    [Theory]
    [InlineData(60)]
    [InlineData(7 * 24 * 3600)]
    public void Run_interval_limits_are_inclusive(int seconds)
    {
        var agent = AgentDefinition.Create(AgentKind.Adapter, "Адаптер", "промпт", TimeSpan.FromSeconds(seconds), null, _time);

        Assert.Equal(TimeSpan.FromSeconds(seconds), agent.RunEvery);
    }

    [Fact]
    public void Unknown_kind_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            AgentDefinition.Create((AgentKind)42, "Кто-то", "промпт", HalfHour, null, _time));
    }

    [Fact]
    public void Update_changes_settings_but_not_kind_or_state()
    {
        var agent = AgentDefinition.Create(AgentKind.Writer, "Автор", "старый", HalfHour, "claude-opus-5-5", _time);
        agent.Enable(_time);
        _time.Advance();

        agent.Update(" Автор 2 ", " новый ", TimeSpan.FromHours(6), null, _time);

        Assert.Equal(AgentKind.Writer, agent.Kind);
        Assert.Equal("Автор 2", agent.Name);
        Assert.Equal("новый", agent.Prompt);
        Assert.Equal(TimeSpan.FromHours(6), agent.RunEvery);
        Assert.Null(agent.Model);
        Assert.True(agent.IsEnabled);
        Assert.Equal(_time.Now, agent.UpdatedAt);
        Assert.True(agent.CreatedAt < agent.UpdatedAt);
    }

    [Fact]
    public void Invalid_update_changes_nothing()
    {
        var agent = AgentDefinition.Create(AgentKind.Writer, "Автор", "промпт", HalfHour, null, _time);
        var updatedAt = agent.UpdatedAt;
        _time.Advance();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            agent.Update("Новое имя", "новый промпт", TimeSpan.Zero, "claude-opus-5-5", _time));

        Assert.Equal("Автор", agent.Name);
        Assert.Equal("промпт", agent.Prompt);
        Assert.Equal(HalfHour, agent.RunEvery);
        Assert.Null(agent.Model);
        Assert.Equal(updatedAt, agent.UpdatedAt);
    }

    [Fact]
    public void Enable_and_disable_switch_state()
    {
        var agent = AgentDefinition.Create(AgentKind.Critic, "Критик", "промпт", HalfHour, null, _time);

        _time.Advance();
        agent.Enable(_time);
        Assert.True(agent.IsEnabled);
        Assert.Equal(_time.Now, agent.UpdatedAt);

        _time.Advance();
        agent.Disable(_time);
        Assert.False(agent.IsEnabled);
        Assert.Equal(_time.Now, agent.UpdatedAt);
    }

    [Fact]
    public void Repeated_enable_keeps_updated_at()
    {
        var agent = AgentDefinition.Create(AgentKind.Critic, "Критик", "промпт", HalfHour, null, _time);
        agent.Enable(_time);
        var updatedAt = agent.UpdatedAt;
        _time.Advance();

        agent.Enable(_time);

        Assert.True(agent.IsEnabled);
        Assert.Equal(updatedAt, agent.UpdatedAt);
    }

    private sealed class ManualTime(DateTimeOffset start) : TimeProvider
    {
        public DateTimeOffset Now { get; private set; } = start;

        public void Advance() => Now = Now.AddMinutes(5);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
