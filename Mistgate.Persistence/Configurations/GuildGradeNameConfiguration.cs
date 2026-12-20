using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Guilds;

namespace Mistgate.Persistence.Configurations;

public sealed class GuildGradeNameConfiguration : IEntityTypeConfiguration<GuildGradeName>
{
    public void Configure(EntityTypeBuilder<GuildGradeName> builder)
    {
        builder.ToTable("guild_grade_names");
        builder.HasKey(g => new { g.GuildId, g.Grade });
    }
}
