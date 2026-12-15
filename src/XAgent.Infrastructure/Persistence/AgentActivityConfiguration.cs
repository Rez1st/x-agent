using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using XAgent.Core.Agents;

namespace XAgent.Infrastructure.Persistence;

// Keyed by agent: one agent cannot run twice at the same time.
public sealed class AgentActivityConfiguration : IEntityTypeConfiguration<AgentActivity>
{
    public void Configure(EntityTypeBuilder<AgentActivity> builder)
    {
        builder.ToTable("AgentActivities");
        builder.HasKey(activity => activity.AgentId);
        builder.Property(activity => activity.AgentId).ValueGeneratedNever();
    }
}
