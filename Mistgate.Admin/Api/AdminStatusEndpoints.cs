using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Mistgate.Admin.Audit;
using Mistgate.Admin.Maintenance;
using Mistgate.Admin.Status;
using Mistgate.Domain.Admin;

namespace Mistgate.Admin.Api;

/// <summary>/admin/api/status, /admin/api/maintenance (state) and /admin/api/audit (the audit log).</summary>
public sealed class AdminStatusEndpoints : IAdminEndpoints
{
    public void Map(RouteGroupBuilder api)
    {
        api.MapGet("/status", (AdminStatusService service) => Results.Ok(service.Current()))
            .WithTags("Status")
            .Produces<AdminStatusView>();

        api.MapGet("/maintenance", (AdminMaintenanceService service) => Results.Ok(service.State()))
            .WithTags("Maintenance")
            .Produces<AdminMaintenanceView>();

        api.MapGet("/audit", async (
                string? action,
                string? target,
                string? actor,
                long? beforeId,
                int? limit,
                AdminAuditService service) =>
                Results.Ok(await service.ListAsync(new AuditQuery(action, target, actor, beforeId, limit ?? 100))))
            .WithTags("Audit")
            .Produces<List<AdminAuditEntry>>();
    }
}
