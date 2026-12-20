using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Mistgate.Admin.Players;
using Mistgate.Admin.Security;
using Mistgate.Admin.WorldEvents;
using Mistgate.Game.GuildWars;

namespace Mistgate.Admin.Api;

/// <summary>
/// /admin/api/world-bosses and /admin/api/guild-wars: schedules and state (everyone), force-spawn / despawn and the
/// guild war overrides (gamemasters and owners). Site kinds: Tournament, Sabuk, Siege, StrongPoint, Plunder, DarkAltar.
/// </summary>
public sealed class AdminWorldEventEndpoints : IAdminEndpoints
{
    public void Map(RouteGroupBuilder api)
    {
        var bosses = api.MapGroup("/world-bosses").WithTags("World events");

        bosses.MapGet("/", (AdminWorldBossService service) => Results.Ok(service.List()))
            .Produces<List<AdminBossScheduleView>>();

        bosses.MapPost("/{timelineId:int}/spawn", async (int timelineId, ClaimsPrincipal user, AdminWorldBossService service) =>
                AdminHttp.From(await service.SpawnAsync(timelineId, AdminHttp.Actor(user))))
            .RequireAuthorization(AdminRoles.GamemasterPolicy)
            .Produces<AdminActionResult>();

        bosses.MapPost("/{timelineId:int}/despawn", async (int timelineId, ClaimsPrincipal user, AdminWorldBossService service) =>
                AdminHttp.From(await service.DespawnAsync(timelineId, AdminHttp.Actor(user))))
            .RequireAuthorization(AdminRoles.GamemasterPolicy)
            .Produces<AdminActionResult>();

        var wars = api.MapGroup("/guild-wars").WithTags("World events");

        wars.MapGet("/", (AdminGuildWarService service) => Results.Ok(service.List()))
            .Produces<List<AdminWarSiteView>>();

        var site = wars.MapGroup("/{kind}/{siteId:int}").RequireAuthorization(AdminRoles.GamemasterPolicy);

        site.MapPost("/force", ForceAsync).Produces<AdminWarSiteView>().ProducesProblem(StatusCodes.Status400BadRequest);
        site.MapDelete("/force", ClearAsync).Produces<AdminWarSiteView>().ProducesProblem(StatusCodes.Status409Conflict);
        site.MapPost("/end", EndAsync).Produces<AdminWarSiteView>().ProducesProblem(StatusCodes.Status409Conflict);
        site.MapPost("/cancel", CancelAsync).Produces<AdminWarSiteView>().ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> ForceAsync(
        string kind,
        int siteId,
        AdminWarForceRequest request,
        ClaimsPrincipal user,
        AdminGuildWarService service)
    {
        return Kind(kind) is { } parsed
            ? AdminHttp.From(await service.ForceAsync(parsed, siteId, request, AdminHttp.Actor(user)))
            : UnknownKind(kind);
    }

    private static async Task<IResult> ClearAsync(string kind, int siteId, ClaimsPrincipal user, AdminGuildWarService service) =>
        Kind(kind) is { } parsed
            ? AdminHttp.From(await service.ClearAsync(parsed, siteId, AdminHttp.Actor(user)))
            : UnknownKind(kind);

    private static async Task<IResult> EndAsync(string kind, int siteId, ClaimsPrincipal user, AdminGuildWarService service) =>
        Kind(kind) is { } parsed
            ? AdminHttp.From(await service.EndAsync(parsed, siteId, AdminHttp.Actor(user)))
            : UnknownKind(kind);

    private static async Task<IResult> CancelAsync(string kind, int siteId, ClaimsPrincipal user, AdminGuildWarService service) =>
        Kind(kind) is { } parsed
            ? AdminHttp.From(await service.CancelAsync(parsed, siteId, AdminHttp.Actor(user)))
            : UnknownKind(kind);

    private static GuildWarKind? Kind(string text) =>
        Enum.TryParse<GuildWarKind>(text, ignoreCase: true, out var kind) ? kind : null;

    private static IResult UnknownKind(string kind) => AdminHttp.NotFound($"unknown war kind {kind}");
}
