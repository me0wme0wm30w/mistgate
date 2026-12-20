using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Guilds;

namespace Mistgate.Persistence.Configurations;

public sealed class GuildTranslationConfiguration : IEntityTypeConfiguration<GuildTranslation>
{
    public void Configure(EntityTypeBuilder<GuildTranslation> builder)
    {
        builder.ToTable("guild_translations");
        builder.HasKey(t => new { t.GuildId, t.ContentsIndex, t.LanguageIdx });
    }
}
