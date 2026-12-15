using XAgent.Core.Posts;

namespace XAgent.Core.Agents;

// An agent that runs on its own schedule (AgentDefinition.RunEvery) instead of for a post.
// It returns new ideas and never saves: the dispatcher saves them with the journal record.
public interface IScheduledAgent
{
    AgentKind Kind { get; }

    Task<IReadOnlyList<Post>> RunAsync(AgentDefinition definition, CancellationToken cancellationToken);
}
