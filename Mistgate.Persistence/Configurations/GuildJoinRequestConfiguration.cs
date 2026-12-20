using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Guilds;

namespace Mistgate.Persistence.Configurations;

public sealed class GuildJoinRequestConfiguration : IEntityTypeConfiguration<GuildJoinRequest>
{
    public void Configure(EntityTypeBuilder<GuildJoinRequest> builder)
    {
        builder.ToTable("guild_join_requests");
        builder.HasKey(r => r.Id);

        builder.HasIndex(r => new { r.GuildId, r.CharacterId, r.Kind }).IsUnique();
        builder.HasIndex(r => r.CharacterId);

        builder.Property(r => r.Kind).HasConversion<int>();
    }
}
