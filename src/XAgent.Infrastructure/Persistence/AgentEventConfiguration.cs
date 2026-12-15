using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using XAgent.Core.Agents;
using XAgent.Core.Events;

namespace XAgent.Infrastructure.Persistence;

// No foreign keys on purpose: the journal is history and outlives renamed or deleted agents.
public sealed class AgentEventConfiguration : IEntityTypeConfiguration<AgentEvent>
{
    public void Configure(EntityTypeBuilder<AgentEvent> builder)
    {
        builder.ToTable("AgentEvents");
        builder.HasKey(record => record.Id);
        builder.Property(record => record.Id).ValueGeneratedNever();
        builder.Property(record => record.AgentKind).HasConversion<string>().HasMaxLength(32);
        builder.Property(record => record.AgentName).HasMaxLength(AgentDefinition.MaxNameLength);
        builder.Property(record => record.Outcome).HasConversion<string>().HasMaxLength(32);
        builder.Property(record => record.FromStatus).HasConversion<string>().HasMaxLength(32);
        builder.Property(record => record.ToStatus).HasConversion<string>().HasMaxLength(32);
        builder.Property(record => record.Detail).HasMaxLength(AgentEvent.MaxDetailLength);
        // Id breaks ties in "latest run" queries, so they read one index entry instead of sorting.
        builder.HasIndex(record => new { record.AgentId, record.OccurredAt, record.Id });
        builder.HasIndex(record => record.OccurredAt);
        builder.HasIndex(record => record.PostId);
    }
}
