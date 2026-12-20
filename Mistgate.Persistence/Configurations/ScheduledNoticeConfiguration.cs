using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Admin;

namespace Mistgate.Persistence.Configurations;

public sealed class ScheduledNoticeConfiguration : IEntityTypeConfiguration<ScheduledNotice>
{
    private const int MaxMessageLength = 500;
    private const int MaxActorLength = 64;

    public void Configure(EntityTypeBuilder<ScheduledNotice> builder)
    {
        builder.ToTable("scheduled_notices");
        builder.HasKey(notice => notice.Id);

        builder.Property(notice => notice.Message).HasMaxLength(MaxMessageLength).IsRequired();
        builder.Property(notice => notice.CreatedBy).HasMaxLength(MaxActorLength);

        builder.HasIndex(notice => notice.NextAt);
    }
}
