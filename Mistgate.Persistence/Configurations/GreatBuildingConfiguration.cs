using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Buildings;

namespace Mistgate.Persistence.Configurations;

public sealed class GreatBuildingConfiguration : IEntityTypeConfiguration<GreatBuilding>
{
    public void Configure(EntityTypeBuilder<GreatBuilding> builder)
    {
        builder.ToTable("great_buildings");
        builder.HasKey(b => new { b.CharacterId, b.BuildingUid });
    }
}
