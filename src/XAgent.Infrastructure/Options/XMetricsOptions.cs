using System.ComponentModel.DataAnnotations;

namespace XAgent.Infrastructure.Options;

public enum XMetricsSourceKind
{
    Csv,
    Api
}

public sealed class XMetricsOptions
{
    public const string SectionName = "XMetrics";

    public XMetricsSourceKind Source { get; init; } = XMetricsSourceKind.Csv;

    [Required]
    public string CsvFolder { get; init; } = "data/local/x-metrics";
}
