using Mistgate.Config;
using Mistgate.Updater.Exceptions;
using Mistgate.Updater.Installation;

namespace Mistgate.Server.Setup;

/// <summary>
/// The settings as the server reads them, for the one-shot commands (check, setup): appsettings.json,
/// appsettings.&lt;environment&gt;.json, environment variables, the command line, then the operator's appsettings.local.json
/// and the environment variables again, all from the content root (the working directory, like the server).
/// </summary>
public static class OperatorConfiguration
{
    /// <summary>The operator's own settings file (git-ignored; template: appsettings.local.example.json).</summary>
    public const string LocalFileName = "appsettings.local.json";

    /// <summary>The GameData folder the server reads (next to the server binaries).</summary>
    public static string GameDataDir => Path.Combine(AppContext.BaseDirectory, "GameData");

    public static ServerConfig Read(string contentRoot, IReadOnlyList<string> overrides)
    {
        var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
            ?? "Production";

        var configuration = new ConfigurationBuilder()
            .SetBasePath(Path.GetFullPath(contentRoot))
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile($"appsettings.{environment}.json", optional: true)
            .AddEnvironmentVariables()
            .AddCommandLine([.. overrides])
            .AddJsonFile(LocalFileName, optional: true)
            .AddEnvironmentVariables()
            .Build();

        return configuration.GetSection("Mistgate").Get<ServerConfig>() ?? new ServerConfig();
    }

    /// <summary>
    /// With the updater enabled, the client version and patch location it installed last (its state file in
    /// <paramref name="gameDataDir"/>), as the server announces them at boot.
    /// </summary>
    public static void ApplyInstalledData(ServerConfig config, string gameDataDir)
    {
        if (!config.Updater.Enabled)
        {
            return;
        }

        try
        {
            if (new InstalledDataStore(new InstallationLayout(gameDataDir)).Load() is { } installed)
            {
                ServerConfigOverrides.Apply(config, installed);
            }
        }
        catch (UpdateFailedException)
        {
            // an unreadable state file: the server keeps the configured values too
        }
    }
}
