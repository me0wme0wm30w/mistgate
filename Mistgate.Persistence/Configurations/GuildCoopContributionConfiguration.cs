using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Guilds;

namespace Mistgate.Persistence.Configurations;

public sealed class GuildCoopContributionConfiguration : IEntityTypeConfiguration<GuildCoopContribution>
{
    public void Configure(EntityTypeBuilder<GuildCoopContribution> builder)
    {
        builder.ToTable("guild_coop_contributions");
        builder.HasKey(contribution => new { contribution.GuildId, contribution.CharacterId });
    }
}
