using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Runtime;

namespace Mistgate.Persistence.Configurations;

public sealed class RuntimeStateRecordConfiguration : IEntityTypeConfiguration<RuntimeStateRecord>
{
    private const int MaxKeyLength = 200;

    public void Configure(EntityTypeBuilder<RuntimeStateRecord> builder)
    {
        builder.ToTable("runtime_state");
        builder.HasKey(record => record.Key);

        builder.Property(record => record.Key).HasMaxLength(MaxKeyLength);
        builder.Property(record => record.Payload).IsRequired();
    }
}
