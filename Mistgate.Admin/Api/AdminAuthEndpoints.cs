using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Mistgate.Admin.Auth;
using Mistgate.Admin.Security;
using Mistgate.Domain.Admin;

namespace Mistgate.Admin.Api;

/// <summary>
/// /admin/api/auth: first-run setup, sign-in / sign-out (an HttpOnly session cookie), the signed-in admin and password
/// change. Setup and sign-in are rate limited per client address.
/// </summary>
public sealed class AdminAuthEndpoints : IAdminEndpoints
{
    public void Map(RouteGroupBuilder api)
    {
        var auth = api.MapGroup("/auth").WithTags("Auth");

        auth.MapGet("/setup", async (AdminAuthService service) =>
                Results.Ok(new AdminSetupState(await service.SetupRequiredAsync())))
            .AllowAnonymous()
            .Produces<AdminSetupState>();

        auth.MapPost("/setup", SetupAsync)
            .AllowAnonymous()
            .RequireRateLimiting(AdminAuthentication.LoginPolicy)
            .Produces<AdminAccountView>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        auth.MapPost("/login", LoginAsync)
            .AllowAnonymous()
            .RequireRateLimiting(AdminAuthentication.LoginPolicy)
            .Produces<AdminAccountView>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        auth.MapPost("/logout", async (HttpContext context) =>
            {
                await context.SignOutAsync(AdminAuthentication.Scheme);
                return Results.NoContent();
            })
            .AllowAnonymous();

        auth.MapGet("/me", MeAsync).Produces<AdminAccountView>();

        auth.MapPost("/password", ChangePasswordAsync)
            .Produces<AdminAccountView>()
            .ProducesProblem(StatusCodes.Status400BadRequest);
    }

    private static async Task<IResult> SetupAsync(AdminSetupRequest request, AdminAuthService service, HttpContext context)
    {
        var outcome = await service.SetupAsync(request);
        if (outcome.Value is { } account)
        {
            await SignInAsync(context, account);
        }

        return AdminHttp.From(outcome.Map(AdminAccountView.From));
    }

    private static async Task<IResult> LoginAsync(AdminLoginRequest request, AdminAuthService service, HttpContext context)
    {
        var outcome = await service.SignInAsync(request);
        if (outcome.Value is { } account)
        {
            await SignInAsync(context, account);
        }

        return AdminHttp.From(outcome.Map(AdminAccountView.From));
    }

    private static async Task<IResult> MeAsync(ClaimsPrincipal user, AdminAuthService service)
    {
        var account = await service.FindAsync(AdminPrincipal.IdOf(user));

        return account is null ? Results.Unauthorized() : Results.Ok(AdminAccountView.From(account));
    }

    private static async Task<IResult> ChangePasswordAsync(
        AdminPasswordRequest request,
        ClaimsPrincipal user,
        AdminAuthService service,
        HttpContext context)
    {
        var outcome = await service.ChangePasswordAsync(AdminPrincipal.IdOf(user), request);
        if (outcome.Value is { } account)
        {
            // The old session ended with the security stamp: this one continues with the new stamp.
            await SignInAsync(context, account);
        }

        return AdminHttp.From(outcome.Map(AdminAccountView.From));
    }

    private static Task SignInAsync(HttpContext context, AdminAccount account) =>
        context.SignInAsync(AdminAuthentication.Scheme, AdminPrincipal.From(account));
}
