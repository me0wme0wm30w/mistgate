using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace Mistgate.Admin.Components.Hosting;

/// <summary>
/// The panel's live connection requests (/admin/_blazor): kept in <see cref="PanelConnections"/> while they last, and
/// refused (503) once the server is stopping, so a tab that reconnects during the drain does not keep the web server
/// open.
/// </summary>
public sealed class PanelConnectionMiddleware(
    RequestDelegate next,
    PanelConnections connections,
    IHostApplicationLifetime lifetime)
{
    private const string ConnectionPath = "/_blazor";

    public async Task InvokeAsync(HttpContext context)
    {
        if (!AdminUiEndpoint.Mounted(context) || !context.Request.Path.StartsWithSegments(ConnectionPath))
        {
            await next(context);
            return;
        }

        if (lifetime.ApplicationStopping.IsCancellationRequested)
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return;
        }

        var id = connections.Add(context);
        try
        {
            await next(context);
        }
        finally
        {
            connections.Remove(id);
        }
    }
}
