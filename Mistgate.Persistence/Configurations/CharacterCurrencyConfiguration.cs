using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Characters;

namespace Mistgate.Persistence.Configurations;

public sealed class CharacterCurrencyConfiguration : IEntityTypeConfiguration<CharacterCurrency>
{
    public void Configure(EntityTypeBuilder<CharacterCurrency> builder)
    {
        builder.ToTable("character_currencies");
        builder.HasKey(x => new { x.CharacterId, x.CostSubType });
    }
}
