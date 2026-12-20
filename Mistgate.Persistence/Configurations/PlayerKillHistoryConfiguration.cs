using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.PlayerKill;

namespace Mistgate.Persistence.Configurations;

public sealed class PlayerKillHistoryConfiguration : IEntityTypeConfiguration<PlayerKillHistory>
{
    public void Configure(EntityTypeBuilder<PlayerKillHistory> builder)
    {
        builder.ToTable("character_pk_history");
        builder.HasKey(h => h.Id);

        builder.HasIndex(h => new { h.CharacterId, h.At });

        builder.Property(h => h.OpponentName).HasMaxLength(32);
    }
}
