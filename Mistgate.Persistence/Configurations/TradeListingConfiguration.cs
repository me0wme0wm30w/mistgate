using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Trade;

namespace Mistgate.Persistence.Configurations;

public sealed class TradeListingConfiguration : IEntityTypeConfiguration<TradeListing>
{
    public void Configure(EntityTypeBuilder<TradeListing> builder)
    {
        builder.ToTable("trade_listings");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.State).HasConversion<int>();

        builder.HasIndex(t => new { t.State, t.ItemIndex });
        builder.HasIndex(t => t.SellerId);
        builder.HasIndex(t => t.BuyerId);
    }
}
