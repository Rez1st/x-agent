namespace XAgent.Core.Agents;

// Exists only while an agent runs: the Worker writes it before the run and removes it after,
// so the Api (another process) can show the agent as working. RunId says whose mark it is, so a
// run removes only its own; ExpiresAt lets a mark left by a crashed or hung Worker be ignored and replaced.
public sealed class AgentActivity
{
    private AgentActivity()
    {
    }

    public Guid AgentId { get; private set; }
    public Guid RunId { get; private set; }
    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public Guid? PostId { get; private set; }

    public static AgentActivity Start(AgentDefinition agent, Guid? postId, TimeSpan lease, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(agent);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(lease, TimeSpan.Zero);
        var now = time.GetUtcNow();
        return new AgentActivity
        {
            AgentId = agent.Id,
            RunId = Guid.CreateVersion7(),
            StartedAt = now,
            ExpiresAt = now + lease,
            PostId = postId
        };
    }

    public bool IsLiveAt(DateTimeOffset now) => ExpiresAt > now;
}
