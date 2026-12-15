using XAgent.Core.Agents;
using XAgent.Core.Posts;

namespace XAgent.Core.Orchestration;

// A post step has PostId; a scheduled step has AgentId of the definition that is due.
public sealed record DueStep(Guid? PostId, AgentKind Agent, Guid? AgentId = null);

public sealed record TickPlan(IReadOnlyList<DueStep> Due, int WaitingForMarketer, int Scheduled)
{
    public bool IsIdle => Due.Count == 0 && WaitingForMarketer == 0 && Scheduled == 0;

    public static TickPlan Build(IEnumerable<Post> posts, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(posts);
        var due = new List<DueStep>();
        var waitingForMarketer = 0;
        var scheduled = 0;

        foreach (var post in posts)
        {
            var step = PostNextStep.For(post);
            if (step.IsDueForAgent(now))
            {
                due.Add(new DueStep(post.Id, step.Agent!.Value));
            }
            else if (step.Owner == StepOwner.Agent)
            {
                scheduled++;
            }
            else if (step.Owner == StepOwner.Marketer)
            {
                waitingForMarketer++;
            }
        }

        return new TickPlan(due, waitingForMarketer, scheduled);
    }

    public string Describe()
    {
        var byAgent = Due.Count == 0
            ? "none"
            : string.Join(", ", Due.GroupBy(step => step.Agent).OrderBy(group => group.Key).Select(group => $"{group.Key} {group.Count()}"));
        return $"due: {byAgent}; waiting for marketer: {WaitingForMarketer}; measurements scheduled: {Scheduled}";
    }
}
