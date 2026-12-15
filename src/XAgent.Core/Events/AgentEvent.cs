using XAgent.Core.Agents;
using XAgent.Core.Orchestration;
using XAgent.Core.Posts;

namespace XAgent.Core.Events;

// One record per real agent run. Skipped steps are not journaled: they would repeat every tick.
public sealed class AgentEvent
{
    public const int MaxDetailLength = 2000;

    private AgentEvent()
    {
    }

    public Guid Id { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }
    public Guid AgentId { get; private set; }
    public AgentKind AgentKind { get; private set; }
    public string AgentName { get; private set; } = "";
    public Guid? PostId { get; private set; }
    public StepOutcome Outcome { get; private set; }
    public PostStatus? FromStatus { get; private set; }
    public PostStatus? ToStatus { get; private set; }
    public string? Detail { get; private set; }

    public static AgentEvent Record(
        AgentDefinition agent,
        StepOutcome outcome,
        TimeProvider time,
        Guid? postId = null,
        PostStatus? fromStatus = null,
        PostStatus? toStatus = null,
        string? detail = null)
    {
        ArgumentNullException.ThrowIfNull(agent);
        ArgumentNullException.ThrowIfNull(time);
        if (outcome is not (StepOutcome.Done or StepOutcome.NoProgress or StepOutcome.Failed))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Only real runs are journaled.");
        }

        var now = time.GetUtcNow();
        return new AgentEvent
        {
            Id = Guid.CreateVersion7(now),
            OccurredAt = now,
            AgentId = agent.Id,
            AgentKind = agent.Kind,
            AgentName = agent.Name,
            PostId = postId,
            Outcome = outcome,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            Detail = Shorten(detail)
        };
    }

    // Error messages can be long; the journal keeps the start.
    private static string? Shorten(string? detail)
    {
        if (string.IsNullOrWhiteSpace(detail))
        {
            return null;
        }

        var value = detail.Trim();
        return value.Length <= MaxDetailLength ? value : value[..MaxDetailLength];
    }
}
