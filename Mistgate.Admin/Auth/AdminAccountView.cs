using Mistgate.Domain.Admin;

namespace Mistgate.Admin.Auth;

/// <summary>An admin account as the panel shows it (never the password hash).</summary>
public sealed record AdminAccountView(
    long Id,
    string Username,
    AdminRole Role,
    bool Disabled,
    DateTime CreatedAt,
    DateTime? LastLoginAt)
{
    public static AdminAccountView From(AdminAccount account) => new(
        account.Id,
        account.Username,
        account.Role,
        account.Disabled,
        account.CreatedAt,
        account.LastLoginAt);
}
