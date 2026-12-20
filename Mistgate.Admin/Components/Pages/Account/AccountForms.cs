using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Mistgate.Admin.Security;
using Mistgate.Domain.Admin;

namespace Mistgate.Admin.Components.Pages.Account;

/// <summary>What the sign-in pages share: starting the session cookie and where to go afterwards.</summary>
public static class AccountForms
{
    public const string Home = AdminAuthentication.PathBase + "/";

    public static Task SignInAsync(HttpContext context, AdminAccount account) =>
        context.SignInAsync(AdminAuthentication.Scheme, AdminPrincipal.From(account));

    /// <summary>The page to return to after signing in: a panel address, never another site.</summary>
    public static string SafeReturn(string? returnUrl)
    {
        var local = returnUrl is { Length: > 1 }
            && returnUrl.StartsWith(AdminAuthentication.PathBase + "/", StringComparison.OrdinalIgnoreCase)
            && !returnUrl.Contains("//")
            && !returnUrl.Contains('\\');

        return local ? returnUrl! : Home;
    }
}
