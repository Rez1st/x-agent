using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using XAgent.Core.Agents;

namespace XAgent.Infrastructure.Persistence;

public sealed class AgentDefinitionConfiguration : IEntityTypeConfiguration<AgentDefinition>
{
    public void Configure(EntityTypeBuilder<AgentDefinition> builder)
    {
        builder.ToTable("Agents");
        builder.HasKey(agent => agent.Id);
        builder.Property(agent => agent.Id).ValueGeneratedNever();
        builder.Property(agent => agent.Kind).HasConversion<string>().HasMaxLength(32);
        builder.Property(agent => agent.Name).HasMaxLength(AgentDefinition.MaxNameLength);
        builder.Property(agent => agent.RunEvery).HasConversion<long>();
        builder.HasIndex(agent => agent.Name).IsUnique();
    }
}
