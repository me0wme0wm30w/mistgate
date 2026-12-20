using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Guilds;

namespace Mistgate.Persistence.Configurations;

public sealed class GuildDonationLogConfiguration : IEntityTypeConfiguration<GuildDonationLog>
{
    public void Configure(EntityTypeBuilder<GuildDonationLog> builder)
    {
        builder.ToTable("guild_donations");
        builder.HasKey(d => d.Id);

        builder.HasIndex(d => new { d.GuildId, d.CharacterId });
    }
}
