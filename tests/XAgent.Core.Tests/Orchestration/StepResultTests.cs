using XAgent.Core.Agents;
using XAgent.Core.Orchestration;

namespace XAgent.Core.Tests.Orchestration;

public class StepResultTests
{
    [Fact]
    public void Empty_results_say_so()
    {
        Assert.Equal("no steps run", StepResult.Describe([]));
    }

    [Fact]
    public void Results_are_grouped_by_agent_and_outcome()
    {
        StepResult[] results =
        [
            new(new DueStep(Guid.NewGuid(), AgentKind.Critic), StepOutcome.Failed, "boom"),
            new(new DueStep(Guid.NewGuid(), AgentKind.Writer), StepOutcome.NoEnabledAgent),
            new(new DueStep(Guid.NewGuid(), AgentKind.Writer), StepOutcome.Done),
            new(new DueStep(Guid.NewGuid(), AgentKind.Writer), StepOutcome.NoEnabledAgent)
        ];

        Assert.Equal("Writer Done 1, Writer NoEnabledAgent 2, Critic Failed 1", StepResult.Describe(results));
    }
}
