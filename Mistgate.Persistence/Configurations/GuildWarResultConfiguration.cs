using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.GuildWars;

namespace Mistgate.Persistence.Configurations;

public sealed class GuildWarResultConfiguration : IEntityTypeConfiguration<GuildWarResult>
{
    public void Configure(EntityTypeBuilder<GuildWarResult> builder)
    {
        builder.ToTable("guild_war_results");
        builder.HasKey(r => r.Id);

        builder.HasIndex(r => new { r.Kind, r.SiteId, r.Cycle, r.Round, r.Slot, r.WorldId }).IsUnique();
        builder.HasIndex(r => r.WinnerGuildId);

        builder.HasMany(r => r.Fighters)
            .WithOne()
            .HasForeignKey(f => f.ResultId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
