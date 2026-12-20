using Microsoft.AspNetCore.Http;

namespace Mistgate.Admin.Components.Hosting;

/// <summary>
/// After routing: the panel's endpoints answer only under /admin, and requests under /admin reach only the panel's
/// endpoints (anything else there is 404, never one of the game's own HTTP endpoints).
/// </summary>
public sealed class AdminUiEndpointGuard(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        var panelEndpoint = context.GetEndpoint()?.Metadata.GetMetadata<AdminUiEndpoint>() is not null;

        if (panelEndpoint != AdminUiEndpoint.Mounted(context))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        }

        return next(context);
    }
}
