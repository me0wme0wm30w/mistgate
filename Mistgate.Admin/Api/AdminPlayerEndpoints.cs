using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Mistgate.Admin.Players;
using Mistgate.Admin.Security;

namespace Mistgate.Admin.Api;

/// <summary>
/// /admin/api/players and /admin/api/accounts: search and view (everyone); kick, ban, mute, gift mail and the move to a
/// safe spot (gamemasters and owners).
/// </summary>
public sealed class AdminPlayerEndpoints : IAdminEndpoints
{
    public void Map(RouteGroupBuilder api)
    {
        var players = api.MapGroup("/players").WithTags("Players");

        players.MapGet("/", async (string? query, int? limit, AdminPlayerService service) =>
                Results.Ok(await service.SearchAsync(query, limit ?? 50)))
            .Produces<List<AdminPlayerSummary>>();

        players.MapGet("/{id:long}", async (long id, AdminPlayerService service) =>
                await service.GetAsync(id) is { } detail ? Results.Ok(detail) : AdminHttp.NotFound("no such character"))
            .Produces<AdminPlayerDetail>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        var actions = players.MapGroup("/{id:long}").RequireAuthorization(AdminRoles.GamemasterPolicy);

        actions.MapPost("/kick", async (long id, AdminKickRequest? request, ClaimsPrincipal user, AdminModerationService service) =>
                AdminHttp.From(await service.KickAsync(id, request ?? new AdminKickRequest(null), AdminHttp.Actor(user))))
            .Produces<AdminActionResult>();

        actions.MapPost("/mute", async (long id, AdminMuteRequest request, ClaimsPrincipal user, AdminModerationService service) =>
                AdminHttp.From(await service.MuteAsync(id, request, AdminHttp.Actor(user))))
            .Produces<AdminActionResult>();

        actions.MapDelete("/mute", async (long id, ClaimsPrincipal user, AdminModerationService service) =>
                AdminHttp.From(await service.UnmuteAsync(id, AdminHttp.Actor(user))))
            .Produces<AdminActionResult>();

        actions.MapPost("/mail", async (long id, AdminMailRequest request, ClaimsPrincipal user, AdminPlayerSupportService service) =>
                AdminHttp.From(await service.SendMailAsync(id, request, AdminHttp.Actor(user))))
            .Produces<AdminActionResult>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        actions.MapPost("/teleport-to-safety", async (long id, ClaimsPrincipal user, AdminPlayerSupportService service) =>
                AdminHttp.From(await service.TeleportToSafetyAsync(id, AdminHttp.Actor(user))))
            .Produces<AdminActionResult>();

        MapAccounts(api.MapGroup("/accounts").WithTags("Players"));
    }

    private static void MapAccounts(RouteGroupBuilder accounts)
    {
        accounts.MapGet("/{id:long}", async (long id, AdminPlayerService service) =>
                await service.AccountAsync(id) is { } account ? Results.Ok(account) : AdminHttp.NotFound("no such account"))
            .Produces<AdminAccountDetail>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        accounts.MapPost("/{id:long}/ban", async (long id, AdminBanRequest request, ClaimsPrincipal user, AdminModerationService service) =>
                AdminHttp.From(await service.BanAsync(id, request, AdminHttp.Actor(user))))
            .RequireAuthorization(AdminRoles.GamemasterPolicy)
            .Produces<AdminActionResult>();

        accounts.MapDelete("/{id:long}/ban", async (long id, ClaimsPrincipal user, AdminModerationService service) =>
                AdminHttp.From(await service.UnbanAsync(id, AdminHttp.Actor(user))))
            .RequireAuthorization(AdminRoles.GamemasterPolicy)
            .Produces<AdminActionResult>();
    }
}
