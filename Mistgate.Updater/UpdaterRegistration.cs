using Microsoft.Extensions.DependencyInjection;
using Mistgate.Config;
using Mistgate.Updater.Infrastructure.Http;
using Mistgate.Updater.Installation;
using Mistgate.Updater.Live;
using Mistgate.Updater.NavMesh;
using Mistgate.Updater.Paks;
using Mistgate.Updater.Protocol;
using Mistgate.Updater.Tables;

namespace Mistgate.Updater;

/// <summary>Registers the updater; the host resolves <see cref="GameDataUpdater"/> and runs it before the game data is loaded.</summary>
public static class UpdaterRegistration
{
    /// <summary>The user agent the game's own downloads send: no custom identification towards the live services.</summary>
    private const string UserAgent = "UnrealEngine";

    /// <param name="gameDataDir">The GameData folder the server loads tables and navmesh from.</param>
    public static IServiceCollection AddGameDataUpdater(this IServiceCollection services, UpdaterSettings settings, string gameDataDir)
    {
        services.AddSingleton(settings);
        services.AddSingleton(new InstallationLayout(gameDataDir));

        services
            .AddHttpClient<LiveHttpClient>(client =>
            {
                // timeouts belong to the resilience pipeline (up to the headers) and to the body idle timeout
                client.Timeout = Timeout.InfiniteTimeSpan;
                client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
            })
            .AddStandardResilienceHandler(options => UpdaterHttpResilience.Configure(options, settings));

        services.AddTransient<VersionCheckClient>();
        services.AddTransient<LiveReleaseSource>();
        services.AddTransient<PakOpener>();
        services.AddTransient<TableStager>();
        services.AddTransient<IProtocolVerifier, ProtocolVerifier>();
        services.AddTransient<INavMeshStage, NavMeshStage>();
        services.AddTransient<InstalledDataStore>();
        services.AddTransient<InstallationSwapper>();
        services.AddTransient<ReleaseInstaller>();
        services.AddTransient<GameDataUpdater>();

        return services;
    }
}
