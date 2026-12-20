using System.Text.Json.Serialization;
using Mistgate.Config;

namespace Mistgate.Server.Http.Bootstrap;

/// <summary>
/// The bootstrap document, the client's first request (its configured server info URL). The client
/// reads OverrideSetting, else BaseSetting[client version] -> service URL/version/login flag.
/// </summary>
public sealed class EnvJsonEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/env/{platform}/env.json", (string platform, ServerConfig config) =>
        {
            var overrideSetting = config.UseOverrideSetting && config.ClientVersions.Count > 0
                ? SettingFor(config, config.ClientVersions[0])
                : null;

            var response = new EnvResponse
            {
                BaseSetting = config.ClientVersions
                    .Distinct()
                    .ToDictionary(version => version, version => SettingFor(config, version)),
                OverrideSetting = overrideSetting,
            };

            return Api.Ok(response);
        });
    }

    private static Dictionary<string, string> SettingFor(ServerConfig config, string version)
    {
        var prefix = config.BootstrapFieldPrefix;

        return new Dictionary<string, string>
        {
            [prefix + "ServiceLogin"] = config.ServiceLogin ? "True" : "False",
            [prefix + "ServiceUrl"] = $"{config.HttpBase}/version/check",
            [prefix + "ServiceVersion"] = version,
        };
    }

    public sealed record EnvResponse
    {
        public Dictionary<string, Dictionary<string, string>> BaseSetting { get; init; } = new();

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Dictionary<string, string>? OverrideSetting { get; init; }
    }
}
