using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Admin;
using Mistgate.Persistence;

namespace Mistgate.Admin.Security;

/// <summary>
/// Whether a signed-in admin's session is still good: the account exists, is enabled and has the same security stamp
/// and role as when the session began (a password change, role change or disable ends older sessions).
/// </summary>
public static class AdminSessionCheck
{
    public static async Task<bool> IsCurrentAsync(GameDbContext db, ClaimsPrincipal? principal, CancellationToken cancel = default)
    {
        if (principal?.Identity?.IsAuthenticated != true)
        {
            return false;
        }

        var id = AdminPrincipal.IdOf(principal);
        var account = await db.Set<AdminAccount>().AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == id, cancel);

        return account is { Disabled: false }
            && principal.FindFirst(AdminAuthentication.StampClaim)?.Value == account.SecurityStamp
            && principal.IsInRole(AdminRoles.NameOf(account.Role));
    }
}
