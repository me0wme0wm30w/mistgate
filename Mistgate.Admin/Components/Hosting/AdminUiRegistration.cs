using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Mistgate.Admin.Components.Shared;
using Mistgate.Admin.Security;

namespace Mistgate.Admin.Components.Hosting;

/// <summary>
/// The web panel under /admin: Razor components rendered on the server (interactive pages over a live connection; the
/// sign-in pages as plain forms), the panel's static files (Bootstrap, Bootstrap Icons, its stylesheet and script) and
/// the sign-out form target. It sits behind the same /admin gate, cookie authentication and role policies as the API.
/// Its live connections are closed on a graceful stop (<see cref="PanelConnectionCloser"/>).
/// </summary>
public static class AdminUiRegistration
{
    public const string LogoutPath = "/logout";

    public static IServiceCollection AddAdminUi(this IServiceCollection services)
    {
        services.AddRazorComponents().AddInteractiveServerComponents();
        services.AddCascadingAuthenticationState();
        services.AddScoped<AuthenticationStateProvider, AdminCircuitAuthentication>();
        services.AddSingleton<AdminScopeRunner>();
        services.AddScoped<ToastNotifier>();
        services.AddScoped<ViewerClock>();
        services.AddSingleton<PanelConnections>();
        services.AddHostedService<PanelConnectionCloser>();

        return services;
    }

    /// <summary>
    /// Before <see cref="AdminPipeline.UseAdmin"/>: mounts the panel at /admin, then routes (so the /admin gate,
    /// authentication and the role policies see the chosen page).
    /// </summary>
    public static IApplicationBuilder UseAdminUi(this IApplicationBuilder app)
    {
        app.UseMiddleware<AdminUiPathBaseMiddleware>();
        app.UseMiddleware<PanelConnectionMiddleware>();
        app.UseRouting();
        app.UseMiddleware<AdminUiEndpointGuard>();

        return app;
    }

    public static IEndpointRouteBuilder MapAdminUi(this IEndpointRouteBuilder endpoints)
    {
        var marker = AdminUiEndpoint.Instance;
        var pages = endpoints.MapRazorComponents<App>().AddInteractiveServerRenderMode().WithMetadata(marker);

        if (StaticAssetsManifest(endpoints.ServiceProvider) is { } manifest)
        {
            endpoints.MapStaticAssets(manifest).WithMetadata(marker);
            pages.WithStaticAssets(manifest);
        }

        endpoints.MapPost(LogoutPath, SignOutAsync).WithMetadata(marker);

        return endpoints;
    }

    private static async Task<IResult> SignOutAsync(HttpContext context, IAntiforgery antiforgery)
    {
        if (!await antiforgery.IsRequestValidAsync(context))
        {
            return Results.BadRequest();
        }

        await context.SignOutAsync(AdminAuthentication.Scheme);

        return Results.LocalRedirect(context.Request.PathBase + "/login");
    }

    /// <summary>The build's list of static files (absent when the host was not built as a web app, e.g. in tests).</summary>
    private static string? StaticAssetsManifest(IServiceProvider services)
    {
        var name = services.GetRequiredService<IWebHostEnvironment>().ApplicationName;
        var path = Path.Combine(AppContext.BaseDirectory, $"{name}.staticwebassets.endpoints.json");

        return File.Exists(path) ? path : null;
    }
}
