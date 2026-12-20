using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Mistgate.Admin.Components.Hosting;
using Mistgate.Admin.Components.Shared;
using Mistgate.Admin.Lookups;
using Mistgate.Admin.Security;
using Mistgate.Domain.Admin;

namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>
/// Renders panel components (bUnit) against a real admin host: the components' admin services, database and game tables
/// are the host's, so a test checks what an action really did. <see cref="SignIn"/> chooses the signed-in admin.
/// </summary>
public sealed class AdminUiContext : IAsyncDisposable
{
    private readonly BunitAuthorizationContext _authorization;

    private AdminUiContext(AdminTestHost host)
    {
        Host = host;
        Bunit = new BunitContext();
        Bunit.Services.AddSingleton(new AdminScopeRunner(host.Get<IServiceScopeFactory>()));
        Bunit.Services.AddSingleton(new AdminLookupService(host.Get<AdminNameIndex>()));
        Bunit.Services.AddScoped<ToastNotifier>();
        Bunit.Services.AddScoped<ViewerClock>();
        Bunit.JSInterop.Setup<string>("mistgateAdmin.timeZone").SetResult("UTC");
        Bunit.Services.AddFallbackServiceProvider(host.Services);
        _authorization = Bunit.AddAuthorization();
        Bunit.SetRendererInfo(new RendererInfo("Server", isInteractive: false));
    }

    public AdminTestHost Host { get; }

    public BunitContext Bunit { get; }

    public ToastNotifier Toasts => Bunit.Services.GetRequiredService<ToastNotifier>();

    public NavigationManager Navigation => Bunit.Services.GetRequiredService<NavigationManager>();

    /// <summary>A host with the owner "owner" (account id 1) already set up.</summary>
    public static async Task<AdminUiContext> StartAsync()
    {
        var host = await AdminTestHost.StartAsync();
        await host.Client.SetupOwnerAsync();

        return new AdminUiContext(host);
    }

    /// <summary>The components see this admin as signed in, with the policies of its role.</summary>
    public void SignIn(string username, AdminRole role, long accountId = 1)
    {
        string[] policies = role switch
        {
            AdminRole.Owner => [AdminRoles.ViewerPolicy, AdminRoles.GamemasterPolicy, AdminRoles.OwnerPolicy],
            AdminRole.Gamemaster => [AdminRoles.ViewerPolicy, AdminRoles.GamemasterPolicy],
            _ => [AdminRoles.ViewerPolicy],
        };

        _authorization.SetAuthorized(username);
        _authorization.SetRoles(AdminRoles.NameOf(role));
        _authorization.SetPolicies(policies);
        _authorization.SetClaims(new Claim(ClaimTypes.NameIdentifier, accountId.ToString()));
    }

    public IRenderedComponent<T> Render<T>(Action<ComponentParameterCollectionBuilder<T>>? parameters = null)
        where T : IComponent =>
        Bunit.Render(parameters ?? (_ => { }));

    public async ValueTask DisposeAsync()
    {
        await Bunit.DisposeAsync();
        await Host.DisposeAsync();
    }
}
