using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using XAgent.Core.Posts;

namespace XAgent.Infrastructure.Persistence;

public sealed class PostConfiguration : IEntityTypeConfiguration<Post>
{
    public void Configure(EntityTypeBuilder<Post> builder)
    {
        builder.ToTable("Posts");
        builder.HasKey(post => post.Id);
        builder.Property(post => post.Id).ValueGeneratedNever();
        builder.Property(post => post.Status).HasConversion<string>().HasMaxLength(32);
        builder.HasIndex(post => post.Status);

        // Hidden from the domain: XAgentDbContext bumps it on every save, and a save
        // based on an older version fails instead of overwriting someone else's change.
        builder.Property<int>(XAgentDbContext.PostVersion).IsConcurrencyToken();
    }
}
