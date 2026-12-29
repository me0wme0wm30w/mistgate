using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Mistgate.Server.Http.Debug;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Admin;

/// <summary>The /debug/* HTTP routes exist only when Developer.DebugRoutes is on (off by default).</summary>
public sealed class DebugRouteTests
{
    private const string NavProbe = "/debug/nav?stage=1&x=0&y=0&z=0";

    private static async Task<HttpStatusCode> ProbeAsync(bool debugRoutes)
    {
        await using var host = await AdminTestHost.StartAsync(
            configure: config => config.Developer.DebugRoutes = debugRoutes,
            endpoints: app => new NavDebugEndpoint().Map(app));

        using var client = host.App.GetTestClient();
        using var response = await client.GetAsync(NavProbe);

        return response.StatusCode;
    }

    [GameDataFact]
    public async Task Debug_routes_are_not_mapped_by_default()
    {
        Assert.Equal(HttpStatusCode.NotFound, await ProbeAsync(debugRoutes: false));
    }

    [GameDataFact]
    public async Task Debug_routes_answer_when_the_developer_setting_is_on()
    {
        Assert.Equal(HttpStatusCode.OK, await ProbeAsync(debugRoutes: true));
    }
}
