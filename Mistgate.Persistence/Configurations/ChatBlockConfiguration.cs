using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Social;

namespace Mistgate.Persistence.Configurations;

public sealed class ChatBlockConfiguration : IEntityTypeConfiguration<ChatBlock>
{
    public void Configure(EntityTypeBuilder<ChatBlock> builder)
    {
        builder.ToTable("chat_blocks");
        builder.HasKey(b => new { b.CharacterId, b.BlockedId });

        builder.HasIndex(b => b.BlockedId);
    }
}
