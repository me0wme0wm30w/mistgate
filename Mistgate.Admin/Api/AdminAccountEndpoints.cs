using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Mistgate.Admin.Auth;
using Mistgate.Admin.Security;

namespace Mistgate.Admin.Api;

/// <summary>/admin/api/admins (owners): list, create, change and delete admin accounts.</summary>
public sealed class AdminAccountEndpoints : IAdminEndpoints
{
    public void Map(RouteGroupBuilder api)
    {
        var admins = api.MapGroup("/admins").WithTags("Admin accounts").RequireAuthorization(AdminRoles.OwnerPolicy);

        admins.MapGet("/", async (AdminAccountService service) => Results.Ok(await service.ListAsync()))
            .Produces<List<AdminAccountView>>();

        admins.MapPost("/", async (AdminAccountCreateRequest request, ClaimsPrincipal user, AdminAccountService service) =>
                AdminHttp.From(await service.CreateAsync(request, AdminHttp.Actor(user))))
            .Produces<AdminAccountView>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        admins.MapPatch("/{id:long}", async (
                long id,
                AdminAccountUpdateRequest request,
                ClaimsPrincipal user,
                AdminAccountService service) =>
                AdminHttp.From(await service.UpdateAsync(id, request, AdminPrincipal.IdOf(user), AdminHttp.Actor(user))))
            .Produces<AdminAccountView>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        admins.MapDelete("/{id:long}", async (long id, ClaimsPrincipal user, AdminAccountService service) =>
                AdminHttp.From(await service.DeleteAsync(id, AdminPrincipal.IdOf(user), AdminHttp.Actor(user))))
            .Produces<AdminAccountView>()
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}
