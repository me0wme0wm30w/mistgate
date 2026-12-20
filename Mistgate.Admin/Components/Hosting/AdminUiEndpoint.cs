using Microsoft.AspNetCore.Http;

namespace Mistgate.Admin.Components.Hosting;

/// <summary>Marks the endpoints of the web panel (pages, live connection, static files, sign-out).</summary>
public sealed class AdminUiEndpoint
{
    public static readonly AdminUiEndpoint Instance = new();

    private AdminUiEndpoint()
    {
    }

    /// <summary>The request came in under /admin and was mounted on the panel.</summary>
    public static bool Mounted(HttpContext context) => context.Items.ContainsKey(Instance);
}
