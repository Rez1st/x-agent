using System.ComponentModel.DataAnnotations;
using XAgent.Core.Orchestration;

namespace XAgent.Worker;

public sealed class OrchestratorOptions
{
    public const string SectionName = "Orchestrator";

    [Range(typeof(TimeSpan), "00:00:05", "01:00:00")]
    public TimeSpan TickInterval { get; set; } = TimeSpan.FromMinutes(1);

    // Cost guard: every Writer or Critic step will spend Claude tokens.
    [Range(1, 100)]
    public int MaxStepsPerTick { get; set; } = 5;

    // Pause after the first failure in a row; each next failure doubles it up to RetryMaxDelay.
    [Range(typeof(TimeSpan), "00:01:00", "01:00:00")]
    public TimeSpan RetryBaseDelay { get; set; } = RetryPolicy.DefaultBaseDelay;

    [Range(typeof(TimeSpan), "00:01:00", "1.00:00:00")]
    public TimeSpan RetryMaxDelay { get; set; } = RetryPolicy.DefaultMaxDelay;
}
