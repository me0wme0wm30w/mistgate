using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Mistgate.Admin.Security;
using Mistgate.Admin.Settings;
using Mistgate.Domain.Admin;

namespace Mistgate.Admin.Api;

/// <summary>
/// /admin/api/settings: the run-time settings with their metadata (everyone), change / reset (owners) and the change
/// history.
/// </summary>
public sealed class AdminSettingsEndpoints : IAdminEndpoints
{
    public void Map(RouteGroupBuilder api)
    {
        var settings = api.MapGroup("/settings").WithTags("Settings");

        settings.MapGet("/", (AdminSettingsService service) => Results.Ok(service.List()))
            .Produces<List<AdminSettingView>>();

        settings.MapGet("/history", async (long? beforeId, int? limit, AdminSettingsService service) =>
                Results.Ok(await service.HistoryAsync(null, beforeId, limit ?? 100)))
            .Produces<List<AdminAuditEntry>>();

        settings.MapGet("/{key}", (string key, AdminSettingsService service) =>
                service.Get(key) is { } view ? Results.Ok(view) : AdminHttp.NotFound($"unknown setting {key}"))
            .Produces<AdminSettingView>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        settings.MapGet("/{key}/history", async (string key, long? beforeId, int? limit, AdminSettingsService service) =>
                Results.Ok(await service.HistoryAsync(key, beforeId, limit ?? 100)))
            .Produces<List<AdminAuditEntry>>();

        settings.MapPut("/{key}", async (
                string key,
                AdminSettingUpdate update,
                ClaimsPrincipal user,
                AdminSettingsService service) =>
                AdminHttp.From(await service.UpdateAsync(key, update.Value, AdminHttp.Actor(user))))
            .RequireAuthorization(AdminRoles.OwnerPolicy)
            .Produces<AdminSettingView>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        settings.MapDelete("/{key}", async (string key, ClaimsPrincipal user, AdminSettingsService service) =>
                AdminHttp.From(await service.ResetAsync(key, AdminHttp.Actor(user))))
            .RequireAuthorization(AdminRoles.OwnerPolicy)
            .Produces<AdminSettingView>()
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
