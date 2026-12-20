using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Characters;

namespace Mistgate.Persistence.Configurations;

public sealed class ClassCustomizeEntryConfiguration : IEntityTypeConfiguration<ClassCustomizeEntry>
{
    public void Configure(EntityTypeBuilder<ClassCustomizeEntry> builder)
    {
        builder.ToTable("character_class_customization");
        builder.HasKey(entry => entry.Id);
        builder.HasIndex(entry => new { entry.CharacterId, entry.ClassId });
    }
}
