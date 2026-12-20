using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Admin;

namespace Mistgate.Persistence.Configurations;

public sealed class AdminAccountConfiguration : IEntityTypeConfiguration<AdminAccount>
{
    private const int MaxUsernameLength = 64;
    private const int MaxHashLength = 512;
    private const int MaxStampLength = 64;

    public void Configure(EntityTypeBuilder<AdminAccount> builder)
    {
        builder.ToTable("admin_accounts");
        builder.HasKey(account => account.Id);

        builder.Property(account => account.Username).HasMaxLength(MaxUsernameLength).IsRequired();
        builder.Property(account => account.PasswordHash).HasMaxLength(MaxHashLength).IsRequired();
        builder.Property(account => account.SecurityStamp).HasMaxLength(MaxStampLength).IsRequired();

        builder.HasIndex(account => account.Username).IsUnique();
    }
}
