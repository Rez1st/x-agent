namespace XAgent.Core.Agents;

public sealed class AgentDefinition
{
    public const int MaxNameLength = 100;
    public static readonly TimeSpan MinRunEvery = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan MaxRunEvery = TimeSpan.FromDays(7);

    private AgentDefinition()
    {
    }

    public Guid Id { get; private set; }
    public AgentKind Kind { get; private set; }
    public string Name { get; private set; } = "";
    public string Prompt { get; private set; } = "";
    public TimeSpan RunEvery { get; private set; }
    public string? Model { get; private set; }
    public bool IsEnabled { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public static AgentDefinition Create(
        AgentKind kind,
        string name,
        string prompt,
        TimeSpan runEvery,
        string? model,
        TimeProvider time)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown agent kind.");
        }

        ArgumentNullException.ThrowIfNull(time);
        var now = time.GetUtcNow();
        return new AgentDefinition
        {
            Id = Guid.CreateVersion7(now),
            Kind = kind,
            Name = ValidName(name),
            Prompt = Required(prompt, nameof(prompt)),
            RunEvery = ValidRunEvery(runEvery),
            Model = OptionalModel(model),
            IsEnabled = false,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void Update(string name, string prompt, TimeSpan runEvery, string? model, TimeProvider time)
    {
        var newName = ValidName(name);
        var newPrompt = Required(prompt, nameof(prompt));
        var newRunEvery = ValidRunEvery(runEvery);
        var newModel = OptionalModel(model);
        ArgumentNullException.ThrowIfNull(time);

        Name = newName;
        Prompt = newPrompt;
        RunEvery = newRunEvery;
        Model = newModel;
        UpdatedAt = time.GetUtcNow();
    }

    public void Enable(TimeProvider time) => SetEnabled(true, time);

    public void Disable(TimeProvider time) => SetEnabled(false, time);

    private void SetEnabled(bool enabled, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        if (IsEnabled == enabled)
        {
            return;
        }

        IsEnabled = enabled;
        UpdatedAt = time.GetUtcNow();
    }

    private static string ValidName(string? name)
    {
        var value = Required(name, nameof(name));
        if (value.Length > MaxNameLength)
        {
            throw new ArgumentException($"Agent name must be at most {MaxNameLength} characters.", nameof(name));
        }

        return value;
    }

    private static TimeSpan ValidRunEvery(TimeSpan runEvery)
    {
        if (runEvery < MinRunEvery || runEvery > MaxRunEvery)
        {
            throw new ArgumentOutOfRangeException(nameof(runEvery), runEvery, "Run interval must be between 1 minute and 7 days.");
        }

        return runEvery;
    }

    // Null means "use Claude:Model from configuration".
    private static string? OptionalModel(string? model) =>
        string.IsNullOrWhiteSpace(model) ? null : model.Trim();

    private static string Required(string? value, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, name);
        return value.Trim();
    }
}
