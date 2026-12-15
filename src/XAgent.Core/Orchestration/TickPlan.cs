using XAgent.Core.Agents;
using XAgent.Core.Posts;

namespace XAgent.Core.Orchestration;

// A post step has PostId; a scheduled step has AgentId of the definition that is due.
public sealed record DueStep(Guid? PostId, AgentKind Agent, Guid? AgentId = null);

public sealed record TickPlan(IReadOnlyList<DueStep> Due, int WaitingForMarketer, int Scheduled, IReadOnlyList<Guid> Broken)
{
    public bool IsIdle => Due.Count == 0 && WaitingForMarketer == 0 && Scheduled == 0 && Broken.Count == 0;

    public static TickPlan Build(IEnumerable<Post> posts, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(posts);
        var due = new List<DueStep>();
        var broken = new List<Guid>();
        var waitingForMarketer = 0;
        var scheduled = 0;

        foreach (var post in posts)
        {
            NextStep step;
            try
            {
                step = PostNextStep.For(post);
            }
            // One inconsistent post must not stop the others; it is reported instead.
            catch (Exception exception) when (exception is InvalidOperationException or ArgumentOutOfRangeException)
            {
                broken.Add(post.Id);
                continue;
            }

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

        return new TickPlan(due, waitingForMarketer, scheduled, broken);
    }

    public string Describe()
    {
        var byAgent = Due.Count == 0
            ? "none"
            : string.Join(", ", Due.GroupBy(step => step.Agent).OrderBy(group => group.Key).Select(group => $"{group.Key} {group.Count()}"));
        var broken = Broken.Count == 0 ? "" : $"; broken: {Broken.Count}";
        return $"due: {byAgent}; waiting for marketer: {WaitingForMarketer}; measurements scheduled: {Scheduled}{broken}";
    }
}
