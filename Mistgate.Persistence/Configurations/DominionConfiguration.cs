using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Dominions;

namespace Mistgate.Persistence.Configurations;

public sealed class DominionConfiguration : IEntityTypeConfiguration<Dominion>
{
    public void Configure(EntityTypeBuilder<Dominion> builder)
    {
        builder.ToTable("dominions");
        builder.HasKey(d => d.Id);

        builder.Property(d => d.Id).ValueGeneratedNever();

        builder.HasIndex(d => d.OwnerGuildId);
    }
}
