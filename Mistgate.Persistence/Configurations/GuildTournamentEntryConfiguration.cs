using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Guilds;

namespace Mistgate.Persistence.Configurations;

public sealed class GuildTournamentEntryConfiguration : IEntityTypeConfiguration<GuildTournamentEntry>
{
    public void Configure(EntityTypeBuilder<GuildTournamentEntry> builder)
    {
        builder.ToTable("guild_tournament_entries");
        builder.HasKey(t => t.GuildId);

        builder.Property(t => t.GuildId).ValueGeneratedNever();
    }
}
