using System.ComponentModel.DataAnnotations;

namespace XAgent.Infrastructure.Options;

public sealed class ClaudeOptions
{
    public const string SectionName = "Claude";

    // Comes from user-secrets locally and Key Vault in Azure; never from appsettings.
    public string? ApiKey { get; init; }

    [Required]
    public string Model { get; init; } = "claude-opus-5-5";

    [Range(1, 128_000)]
    public int MaxTokens { get; init; } = 16_000;
}
