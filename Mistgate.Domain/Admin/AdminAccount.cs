namespace Mistgate.Domain.Admin;

/// <summary>An operator account of the admin panel. The password is kept only as a salted hash.</summary>
public sealed class AdminAccount
{
    public long Id { get; set; }

    public string Username { get; set; } = "";

    public string PasswordHash { get; set; } = "";

    public AdminRole Role { get; set; } = AdminRole.Viewer;

    /// <summary>A disabled account cannot sign in; its existing sessions end at their next request.</summary>
    public bool Disabled { get; set; }

    /// <summary>Changes on every password change, role change or disable: sessions issued before it end.</summary>
    public string SecurityStamp { get; set; } = Guid.NewGuid().ToString("N");

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? LastLoginAt { get; set; }
}
