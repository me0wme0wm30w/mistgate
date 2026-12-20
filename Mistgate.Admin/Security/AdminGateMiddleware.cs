using System.Net;
using Microsoft.AspNetCore.Http;
using Mistgate.Config;

namespace Mistgate.Admin.Security;

/// <summary>
/// Guards everything under /admin: answers 404 while the admin panel is disabled (Mistgate:Admin:Enabled), and to
/// non-loopback clients unless Mistgate:Admin:AllowRemote is set. The local stop path is served to loopback clients even
/// when the panel is disabled (deploy scripts stop the server through it).
/// </summary>
public sealed class AdminGateMiddleware(RequestDelegate next, ServerConfig config)
{
    public Task InvokeAsync(HttpContext context)
    {
        // The panel's pages run with /admin as the path base: the gate looks at the whole path.
        var path = context.Request.PathBase.Add(context.Request.Path);
        if (!path.StartsWithSegments(AdminAuthentication.PathBase))
        {
            return next(context);
        }

        var loopback = IsLoopback(context);
        var stop = path.Equals(AdminAuthentication.StopPath, StringComparison.OrdinalIgnoreCase);

        var allowed = stop
            ? loopback || (config.Admin.Enabled && config.Admin.AllowRemote)
            : config.Admin.Enabled && (loopback || config.Admin.AllowRemote);

        if (!allowed)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        }

        return next(context);
    }

    /// <summary>The request comes from this machine (an unknown address counts as remote).</summary>
    public static bool IsLoopback(HttpContext context) =>
        context.Connection.RemoteIpAddress is { } address && IPAddress.IsLoopback(address);
}
