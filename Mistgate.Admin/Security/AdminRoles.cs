using Mistgate.Domain.Admin;

namespace Mistgate.Admin.Security;

/// <summary>Role claim values of the admin roles (<see cref="AdminRole"/>) and the authorization policies built on them.</summary>
public static class AdminRoles
{
    public const string Owner = "owner";
    public const string Gamemaster = "gamemaster";
    public const string Viewer = "viewer";

    /// <summary>Any signed-in admin (viewer, gamemaster, owner).</summary>
    public const string ViewerPolicy = "admin.viewer";

    /// <summary>Gamemasters and owners: player actions, announcements, world events.</summary>
    public const string GamemasterPolicy = "admin.gamemaster";

    /// <summary>Owners only: settings, admin accounts, maintenance.</summary>
    public const string OwnerPolicy = "admin.owner";

    public static string NameOf(AdminRole role) => role switch
    {
        AdminRole.Owner => Owner,
        AdminRole.Gamemaster => Gamemaster,
        _ => Viewer,
    };
}
