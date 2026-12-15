using System.ComponentModel.DataAnnotations;

namespace XAgent.Worker;

public sealed class OrchestratorOptions
{
    public const string SectionName = "Orchestrator";

    [Range(typeof(TimeSpan), "00:00:05", "01:00:00")]
    public TimeSpan TickInterval { get; set; } = TimeSpan.FromMinutes(1);

    // Cost guard: every Writer or Critic step will spend Claude tokens.
    [Range(1, 100)]
    public int MaxStepsPerTick { get; set; } = 5;
}
