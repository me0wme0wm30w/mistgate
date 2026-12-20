using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Settings;

namespace Mistgate.Persistence.Configurations;

public sealed class GameSettingOverrideConfiguration : IEntityTypeConfiguration<GameSettingOverride>
{
    private const int MaxKeyLength = 200;
    private const int MaxActorLength = 64;

    public void Configure(EntityTypeBuilder<GameSettingOverride> builder)
    {
        builder.ToTable("setting_overrides");
        builder.HasKey(setting => setting.Key);

        builder.Property(setting => setting.Key).HasMaxLength(MaxKeyLength);
        builder.Property(setting => setting.Value).IsRequired();
        builder.Property(setting => setting.UpdatedBy).HasMaxLength(MaxActorLength);
    }
}
