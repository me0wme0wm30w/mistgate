using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Content;

namespace Mistgate.Persistence.Configurations;

public sealed class ContentProgressConfiguration : IEntityTypeConfiguration<ContentProgress>
{
    public void Configure(EntityTypeBuilder<ContentProgress> builder)
    {
        builder.ToTable("character_content_progress");
        builder.HasKey(p => new { p.CharacterId, p.Kind, p.Key });

        builder.Property(p => p.Kind).HasMaxLength(32);
    }
}
