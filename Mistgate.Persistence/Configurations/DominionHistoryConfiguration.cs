using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Dominions;

namespace Mistgate.Persistence.Configurations;

public sealed class DominionHistoryConfiguration : IEntityTypeConfiguration<DominionHistory>
{
    public void Configure(EntityTypeBuilder<DominionHistory> builder)
    {
        builder.ToTable("dominion_histories");
        builder.HasKey(h => h.Id);

        builder.HasIndex(h => new { h.DominionId, h.IsStorage });
    }
}
