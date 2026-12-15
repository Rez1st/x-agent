namespace XAgent.Core.Agents;

// Exists only while an agent runs: the Worker writes it before the run and removes it after,
// so the Api (another process) can show the agent as working.
public sealed class AgentActivity
{
    private AgentActivity()
    {
    }

    public Guid AgentId { get; private set; }
    public DateTimeOffset StartedAt { get; private set; }
    public Guid? PostId { get; private set; }

    public static AgentActivity Start(AgentDefinition agent, Guid? postId, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(agent);
        ArgumentNullException.ThrowIfNull(time);
        return new AgentActivity
        {
            AgentId = agent.Id,
            StartedAt = time.GetUtcNow(),
            PostId = postId
        };
    }
}
