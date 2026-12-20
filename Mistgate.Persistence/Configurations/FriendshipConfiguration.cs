using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Social;

namespace Mistgate.Persistence.Configurations;

public sealed class FriendshipConfiguration : IEntityTypeConfiguration<Friendship>
{
    public void Configure(EntityTypeBuilder<Friendship> builder)
    {
        builder.ToTable("character_friends");
        builder.HasKey(f => new { f.CharacterId, f.FriendId });

        builder.HasIndex(f => f.FriendId);
    }
}
