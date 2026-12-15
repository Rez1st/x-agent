using System.ComponentModel.DataAnnotations;

namespace XAgent.Infrastructure.Options;

// Read from the "Orchestrator" section next to the Worker's own loop settings.
public sealed class AgentRunOptions
{
    public const string SectionName = "Orchestrator";

    // One hung Claude call must not stop every other step; a long call with thinking fits well inside.
    [Range(typeof(TimeSpan), "00:00:30", "02:00:00")]
    public TimeSpan StepTimeout { get; set; } = TimeSpan.FromMinutes(15);
}
