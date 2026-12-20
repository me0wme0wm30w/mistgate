using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Guilds;

namespace Mistgate.Persistence.Configurations;

public sealed class GuildGiftConfiguration : IEntityTypeConfiguration<GuildGift>
{
    public void Configure(EntityTypeBuilder<GuildGift> builder)
    {
        builder.ToTable("guild_gifts");
        builder.HasKey(g => g.Id);

        builder.HasIndex(g => new { g.CharacterId, g.TabType });
    }
}
