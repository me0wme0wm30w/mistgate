using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Mistgate.Admin.Announcements;
using Mistgate.Admin.Security;

namespace Mistgate.Admin.Api;

/// <summary>/admin/api/announcements: a server notice now, and scheduled notices (sending needs a gamemaster).</summary>
public sealed class AdminAnnouncementEndpoints : IAdminEndpoints
{
    public void Map(RouteGroupBuilder api)
    {
        var announcements = api.MapGroup("/announcements").WithTags("Announcements");

        announcements.MapPost("/", SendAsync)
            .RequireAuthorization(AdminRoles.GamemasterPolicy)
            .Produces<AdminNoticeResult>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        announcements.MapGet("/scheduled", async (AdminAnnouncementService service) =>
                Results.Ok(await service.ListScheduledAsync()))
            .Produces<List<AdminScheduledNoticeView>>();

        announcements.MapPost("/scheduled", ScheduleAsync)
            .RequireAuthorization(AdminRoles.GamemasterPolicy)
            .Produces<AdminScheduledNoticeView>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        announcements.MapDelete("/scheduled/{id:long}", CancelAsync)
            .RequireAuthorization(AdminRoles.GamemasterPolicy)
            .Produces<AdminScheduledNoticeView>()
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> SendAsync(
        AdminNoticeRequest request,
        ClaimsPrincipal user,
        AdminAnnouncementService service) =>
        AdminHttp.From(await service.SendNowAsync(request, AdminHttp.Actor(user)));

    private static async Task<IResult> ScheduleAsync(
        AdminScheduleRequest request,
        ClaimsPrincipal user,
        AdminAnnouncementService service) =>
        AdminHttp.From(await service.ScheduleAsync(request, AdminHttp.Actor(user)));

    private static async Task<IResult> CancelAsync(long id, ClaimsPrincipal user, AdminAnnouncementService service) =>
        AdminHttp.From(await service.CancelAsync(id, AdminHttp.Actor(user)));
}
