using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Characters;

namespace Mistgate.Persistence.Configurations;

public sealed class CharacterConfiguration : IEntityTypeConfiguration<Character>
{
    public void Configure(EntityTypeBuilder<Character> builder)
    {
        builder.ToTable("characters");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Name).HasMaxLength(24).IsRequired().UseCollation("NOCASE");

        builder.HasIndex(c => c.Name).IsUnique();
        builder.HasIndex(c => new { c.AccountId, c.WorldId, c.Slot });

        builder.HasOne(c => c.Account)
            .WithMany(a => a.Characters)
            .HasForeignKey(c => c.AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.OwnsOne(c => c.Location, location =>
        {
            location.Property(p => p.StageId).HasColumnName("stage_id");
            location.Property(p => p.X).HasColumnName("pos_x");
            location.Property(p => p.Y).HasColumnName("pos_y");
            location.Property(p => p.Z).HasColumnName("pos_z");
        });

        builder.OwnsOne(c => c.Vitals, vitals =>
        {
            vitals.Property(p => p.Hp).HasColumnName("hp");
            vitals.Property(p => p.Mana).HasColumnName("mana");
            vitals.Property(p => p.Vigor).HasColumnName("vigor");
            vitals.Property(p => p.Rage).HasColumnName("rage");
        });

        builder.OwnsMany(c => c.Customization, customization =>
        {
            customization.ToTable("character_customization");
            customization.WithOwner().HasForeignKey("CharacterId");
            customization.Property<int>("Id");
            customization.HasKey("Id");
        });

        builder.HasMany(c => c.Items).WithOne().HasForeignKey(i => i.CharacterId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(c => c.Skills).WithOne().HasForeignKey(s => s.CharacterId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(c => c.Quests).WithOne().HasForeignKey(q => q.CharacterId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(c => c.Currencies).WithOne().HasForeignKey(x => x.CharacterId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(c => c.QuickSlots).WithOne().HasForeignKey(x => x.CharacterId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(c => c.Options).WithOne().HasForeignKey(x => x.CharacterId).OnDelete(DeleteBehavior.Cascade);
    }
}
