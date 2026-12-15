using Microsoft.EntityFrameworkCore;
using XAgent.Core.Agents;
using XAgent.Core.Events;
using XAgent.Core.Posts;

namespace XAgent.Infrastructure.Persistence;

public sealed class XAgentDbContext(DbContextOptions<XAgentDbContext> options) : DbContext(options)
{
    public const string PostVersion = "Version";

    public DbSet<Post> Posts => Set<Post>();
    public DbSet<AgentDefinition> Agents => Set<AgentDefinition>();
    public DbSet<AgentEvent> AgentEvents => Set<AgentEvent>();
    public DbSet<AgentActivity> AgentActivities => Set<AgentActivity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(XAgentDbContext).Assembly);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        BumpPostVersions();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        BumpPostVersions();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void BumpPostVersions()
    {
        foreach (var entry in ChangeTracker.Entries<Post>().Where(entry => entry.State == EntityState.Modified))
        {
            var version = entry.Property<int>(PostVersion);
            version.CurrentValue = version.OriginalValue + 1;
        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // SQLite cannot compare or sort DateTimeOffset; UTC ticks keep both working.
        if (Database.IsSqlite())
        {
            configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcTicksConverter>();
        }
    }
}
