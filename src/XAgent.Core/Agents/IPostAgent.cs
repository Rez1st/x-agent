using XAgent.Core.Posts;

namespace XAgent.Core.Agents;

// One run = one atomic operation on one post. The agent changes the post only through
// its methods and never saves: the dispatcher saves everything at once or nothing.
public interface IPostAgent
{
    AgentKind Kind { get; }

    Task RunAsync(AgentDefinition definition, Post post, CancellationToken cancellationToken);
}
