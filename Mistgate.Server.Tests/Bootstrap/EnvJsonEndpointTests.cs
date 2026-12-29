using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Mistgate.Server.Http.Bootstrap;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Bootstrap;

/// <summary>
/// The bootstrap document names its service fields with the configured prefix, so the client finds its version check.
/// </summary>
public sealed class EnvJsonEndpointTests
{
    [GameDataFact]
    public async Task The_service_fields_carry_the_configured_prefix()
    {
        await using var host = await AdminTestHost.StartAsync(
            config =>
            {
                config.BootstrapFieldPrefix = "Test";
                config.ClientVersions = ["1.2.3"];
            },
            endpoints: app => new EnvJsonEndpoint().Map(app));

        var body = await host.App.GetTestClient().GetStringAsync("/env/AOS/env.json");
        var setting = JsonDocument.Parse(body).RootElement.GetProperty("BaseSetting").GetProperty("1.2.3");

        Assert.Equal("True", setting.GetProperty("TestServiceLogin").GetString());
        Assert.EndsWith("/version/check", setting.GetProperty("TestServiceUrl").GetString());
        Assert.Equal("1.2.3", setting.GetProperty("TestServiceVersion").GetString());
    }
}
