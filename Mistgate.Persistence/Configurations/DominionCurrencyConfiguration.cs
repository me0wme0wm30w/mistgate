using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Dominions;

namespace Mistgate.Persistence.Configurations;

public sealed class DominionCurrencyConfiguration : IEntityTypeConfiguration<DominionCurrency>
{
    public void Configure(EntityTypeBuilder<DominionCurrency> builder)
    {
        builder.ToTable("dominion_currencies");
        builder.HasKey(c => new { c.DominionId, c.CostType });
    }
}
