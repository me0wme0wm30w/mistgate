using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Dominions;

namespace Mistgate.Persistence.Configurations;

public sealed class SiegeBidConfiguration : IEntityTypeConfiguration<SiegeBid>
{
    public void Configure(EntityTypeBuilder<SiegeBid> builder)
    {
        builder.ToTable("siege_bids");
        builder.HasKey(b => new { b.SiegeTid, b.GuildId });
    }
}
