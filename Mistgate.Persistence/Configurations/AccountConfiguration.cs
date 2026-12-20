using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Accounts;

namespace Mistgate.Persistence.Configurations;

public sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.ToTable("accounts");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.Login).HasMaxLength(200).IsRequired();
        builder.Property(a => a.PlayerKey).HasMaxLength(64).IsRequired();
        builder.Property(a => a.LanguageCode).HasMaxLength(8);
        builder.Property(a => a.BirthDate).HasMaxLength(16);
        builder.Property(a => a.ZipCode).HasMaxLength(16);
        builder.Property(a => a.BanReason).HasMaxLength(500);

        builder.HasIndex(a => a.Login).IsUnique();
        builder.HasIndex(a => a.PlayerKey).IsUnique();
    }
}
