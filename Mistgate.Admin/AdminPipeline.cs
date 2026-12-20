using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Mistgate.Admin.Api;
using Mistgate.Admin.Security;
using Mistgate.Config;

namespace Mistgate.Admin;

/// <summary>
/// The admin panel in the HTTP pipeline: the /admin gate (enabled, loopback unless remote access is allowed), cookie
/// authentication, authorization, the sign-in rate limit and form protection; then the routes: the local stop path always, the rest of
/// /admin/api (signed-in admins; owners / gamemasters where noted) and its OpenAPI document at
/// /admin/api/openapi/admin.json only while the panel is enabled. UI components go under /admin as well.
/// </summary>
public static class AdminPipeline
{
    public const string OpenApiPattern = AdminAuthentication.ApiBase + "/openapi/{documentName}.json";

    public static IApplicationBuilder UseAdmin(this IApplicationBuilder app)
    {
        app.UseMiddleware<AdminGateMiddleware>();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();
        app.UseAntiforgery();

        return app;
    }

    /// <summary>Maps the admin routes; returns how many endpoint groups were mapped (0 = panel disabled).</summary>
    public static int MapAdmin(this IEndpointRouteBuilder app, ServerConfig config)
    {
        AdminStopEndpoint.Map(app);

        // Unknown admin paths are 404, not the game services' generic fallback answer.
        app.MapFallback(AdminAuthentication.PathBase + "/{**path}", () => Results.NotFound());

        if (!config.Admin.Enabled)
        {
            return 0;
        }

        app.MapOpenApi(OpenApiPattern).AllowAnonymous();

        var api = app.MapGroup(AdminAuthentication.ApiBase).RequireAuthorization(AdminRoles.ViewerPolicy);

        return AdminEndpointDiscovery.MapAll(api);
    }
}
