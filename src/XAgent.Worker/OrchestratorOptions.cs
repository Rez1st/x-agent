using System.ComponentModel.DataAnnotations;

namespace XAgent.Worker;

public sealed class OrchestratorOptions
{
    public const string SectionName = "Orchestrator";

    [Range(typeof(TimeSpan), "00:00:05", "01:00:00")]
    public TimeSpan TickInterval { get; set; } = TimeSpan.FromMinutes(1);
}
