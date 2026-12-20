using System.Security.Claims;
using Mistgate.Domain.Admin;

namespace Mistgate.Admin.Security;

/// <summary>The signed-in admin as claims: account id, username, role and the account's security stamp.</summary>
public static class AdminPrincipal
{
    public static ClaimsPrincipal From(AdminAccount account)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, account.Id.ToString()),
            new(ClaimTypes.Name, account.Username),
            new(ClaimTypes.Role, AdminRoles.NameOf(account.Role)),
            new(AdminAuthentication.StampClaim, account.SecurityStamp),
        };

        return new ClaimsPrincipal(new ClaimsIdentity(claims, AdminAuthentication.Scheme));
    }

    /// <summary>Account id of a signed-in admin (0 = none).</summary>
    public static long IdOf(ClaimsPrincipal user) =>
        long.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    /// <summary>Who an action is attributed to in the audit log.</summary>
    public static string ActorOf(ClaimsPrincipal user) => user.Identity?.Name ?? "unknown";
}
