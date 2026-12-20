using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Dominions;

namespace Mistgate.Persistence.Configurations;

public sealed class DominionAppointmentConfiguration : IEntityTypeConfiguration<DominionAppointment>
{
    public void Configure(EntityTypeBuilder<DominionAppointment> builder)
    {
        builder.ToTable("dominion_appointments");
        builder.HasKey(a => a.Id);

        builder.HasIndex(a => new { a.DominionId, a.Kind, a.Tid });

        builder.Property(a => a.Kind).HasConversion<int>();
    }
}
