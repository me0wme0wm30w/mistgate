using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Dominions;

namespace Mistgate.Persistence.Configurations;

public sealed class DominionWantedConfiguration : IEntityTypeConfiguration<DominionWanted>
{
    public void Configure(EntityTypeBuilder<DominionWanted> builder)
    {
        builder.ToTable("dominion_wanted");
        builder.HasKey(w => w.TargetCharacterId);

        builder.Property(w => w.TargetCharacterId).ValueGeneratedNever();
    }
}
