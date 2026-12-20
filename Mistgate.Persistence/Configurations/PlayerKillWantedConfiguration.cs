using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.PlayerKill;

namespace Mistgate.Persistence.Configurations;

public sealed class PlayerKillWantedConfiguration : IEntityTypeConfiguration<PlayerKillWanted>
{
    public void Configure(EntityTypeBuilder<PlayerKillWanted> builder)
    {
        builder.ToTable("pk_wanted");
        builder.HasKey(w => w.Id);

        builder.HasIndex(w => w.TargetId);
        builder.HasIndex(w => w.EndsAt);
    }
}
