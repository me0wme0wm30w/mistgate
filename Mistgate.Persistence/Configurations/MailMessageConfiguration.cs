using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Mail;

namespace Mistgate.Persistence.Configurations;

public sealed class MailMessageConfiguration : IEntityTypeConfiguration<MailMessage>
{
    public void Configure(EntityTypeBuilder<MailMessage> builder)
    {
        builder.ToTable("mails");
        builder.HasKey(m => m.Id);

        builder.HasIndex(m => new { m.ReceiverId, m.SentAt });

        builder.Ignore(m => m.HasPendingGift);

        builder.HasMany(m => m.Attachments).WithOne().HasForeignKey(a => a.MailId).OnDelete(DeleteBehavior.Cascade);
    }
}
