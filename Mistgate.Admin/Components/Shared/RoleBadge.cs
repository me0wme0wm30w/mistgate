using Mistgate.Admin.Security;
using Mistgate.Domain.Admin;

namespace Mistgate.Admin.Components.Shared;

/// <summary>Badge colours of the admin roles (owner, gamemaster, viewer).</summary>
public static class RoleBadge
{
    public static string ClassOf(string role) => role switch
    {
        AdminRoles.Owner => "text-bg-danger",
        AdminRoles.Gamemaster => "text-bg-primary",
        _ => "text-bg-secondary",
    };

    public static string ClassOf(AdminRole role) => ClassOf(AdminRoles.NameOf(role));
}
