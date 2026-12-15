using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using XAgent.Core.Notifications;
using XAgent.Infrastructure.Notifications;
using XAgent.Infrastructure.Options;
using XAgent.Infrastructure.Orchestration;
using XAgent.Infrastructure.Persistence;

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

    public static IServiceCollection AddXAgentStorage(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<StorageOptions>()
            .Bind(configuration.GetSection(StorageOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddDbContext<XAgentDbContext>((provider, options) =>
        {
            var storage = provider.GetRequiredService<IOptions<StorageOptions>>().Value;
            options.UseSqlite(SqliteStorage.Prepare(storage.ConnectionString));
        });

        return services;
    }

    public static IServiceCollection AddXAgentOrchestration(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AgentRunOptions>()
            .Bind(configuration.GetSection(AgentRunOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<INotifier, LogNotifier>();
        services.AddSingleton<AgentDispatcher>();
        return services;
    }

    public static async Task MigrateXAgentDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<XAgentDbContext>();
        await db.Database.MigrateAsync(cancellationToken);

        // Worker and Api share the file: in WAL mode the Api's reads do not block the Worker's writes.
        // The mode is stored in the file, so setting it once is enough.
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", cancellationToken);
    }
}
