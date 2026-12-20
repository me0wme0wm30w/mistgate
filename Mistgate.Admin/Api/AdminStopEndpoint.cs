using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Mistgate.Admin.Maintenance;
using Mistgate.Admin.Security;

namespace Mistgate.Admin.Api;

/// <summary>
/// POST /admin/api/maintenance/stop: the graceful stop. Accepted from a signed-in owner, or without signing in from a
/// loopback client that sends the local stop token (header X-Mistgate-Stop-Token, the content of the admin.stop-token
/// file): deploy scripts on the server machine use that. Mapped even while the admin panel is disabled.
/// </summary>
public static class AdminStopEndpoint
{
    public const string TokenActor = "local stop token";

    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapPost(AdminAuthentication.StopPath, StopAsync)
            .AllowAnonymous()
            .RequireRateLimiting(AdminAuthentication.StopPolicy)
            .WithTags("Maintenance")
            .Produces<AdminMaintenanceView>(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status401Unauthorized);
    }

    private static async Task<IResult> StopAsync(
        HttpContext context,
        AdminStopToken stopToken,
        AdminMaintenanceService maintenance)
    {
        var actor = Actor(context, stopToken);
        if (actor is null)
        {
            return Results.Problem(detail: "an owner session or the local stop token is required", statusCode: 401);
        }

        return Results.Accepted(value: await maintenance.StopAsync(actor));
    }

    /// <summary>Who may stop: the token holder on this machine, or a signed-in owner (when the panel is enabled).</summary>
    private static string? Actor(HttpContext context, AdminStopToken stopToken)
    {
        if (context.Request.Headers.TryGetValue(AdminAuthentication.StopTokenHeader, out var token))
        {
            return AdminGateMiddleware.IsLoopback(context) && stopToken.Matches(token.ToString()) ? TokenActor : null;
        }

        var user = context.User;

        return user.Identity?.IsAuthenticated == true && user.IsInRole(AdminRoles.Owner)
            ? AdminPrincipal.ActorOf(user)
            : null;
    }
}
