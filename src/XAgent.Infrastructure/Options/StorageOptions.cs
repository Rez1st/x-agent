using System.ComponentModel.DataAnnotations;

namespace XAgent.Infrastructure.Options;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    public const string DefaultConnectionString = "Data Source=data/local/xagent.db";

    [Required]
    public string ConnectionString { get; set; } = DefaultConnectionString;
}
