using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using XAgent.Infrastructure.Options;

namespace XAgent.Infrastructure;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddXAgentOptions(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ClaudeOptions>()
            .Bind(configuration.GetSection(ClaudeOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<XMetricsOptions>()
            .Bind(configuration.GetSection(XMetricsOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services;
    }
}
