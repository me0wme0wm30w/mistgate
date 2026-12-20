using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Guilds;

namespace Mistgate.Persistence.Configurations;

public sealed class GuildWantedConfiguration : IEntityTypeConfiguration<GuildWanted>
{
    public void Configure(EntityTypeBuilder<GuildWanted> builder)
    {
        builder.ToTable("guild_wanted");
        builder.HasKey(w => w.Id);

        builder.HasIndex(w => new { w.GuildId, w.TargetCharacterId }).IsUnique();
    }
}
