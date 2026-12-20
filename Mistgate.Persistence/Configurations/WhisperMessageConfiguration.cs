using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Chatting;

namespace Mistgate.Persistence.Configurations;

public sealed class WhisperMessageConfiguration : IEntityTypeConfiguration<WhisperMessage>
{
    public void Configure(EntityTypeBuilder<WhisperMessage> builder)
    {
        builder.ToTable("whisper_messages");
        builder.HasKey(m => m.Id);

        builder.Property(m => m.Message).HasMaxLength(512);

        builder.HasIndex(m => new { m.SenderId, m.ReceiverId, m.SentAt });
        builder.HasIndex(m => new { m.ReceiverId, m.SentAt });
    }
}
