using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Guilds;

namespace Mistgate.Persistence.Configurations;

public sealed class GuildRelationConfiguration : IEntityTypeConfiguration<GuildRelation>
{
    public void Configure(EntityTypeBuilder<GuildRelation> builder)
    {
        builder.ToTable("guild_relations");
        builder.HasKey(r => r.Id);

        builder.HasIndex(r => new { r.GuildId, r.TargetGuildId, r.Kind }).IsUnique();
        builder.HasIndex(r => r.TargetGuildId);

        builder.Property(r => r.Kind).HasConversion<int>();
    }
}
