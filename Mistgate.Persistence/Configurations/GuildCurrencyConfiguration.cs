using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Guilds;

namespace Mistgate.Persistence.Configurations;

public sealed class GuildCurrencyConfiguration : IEntityTypeConfiguration<GuildCurrency>
{
    public void Configure(EntityTypeBuilder<GuildCurrency> builder)
    {
        builder.ToTable("guild_currencies");
        builder.HasKey(c => new { c.GuildId, c.CostType });
    }
}
