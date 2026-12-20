using Microsoft.AspNetCore.Http;
using Mistgate.Admin.Security;

namespace Mistgate.Admin.Components.Hosting;

/// <summary>
/// Mounts the panel's pages at /admin: before routing, a request for /admin/... (other than the API) gets /admin as its
/// path base, so the pages, their live connection and their static files are matched relative to the panel and see
/// their own addresses relative to it (links, redirects, the active menu entry).
/// </summary>
public sealed class AdminUiPathBaseMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        var panel = request.Path.StartsWithSegments(AdminAuthentication.PathBase, out var rest)
            && !request.Path.StartsWithSegments(AdminAuthentication.ApiBase);

        if (panel)
        {
            request.PathBase = request.PathBase.Add(AdminAuthentication.PathBase);
            request.Path = rest.HasValue ? rest : "/";
            context.Items[AdminUiEndpoint.Instance] = true;
        }

        return next(context);
    }
}
