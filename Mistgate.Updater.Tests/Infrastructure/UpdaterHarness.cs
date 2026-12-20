using Microsoft.Extensions.DependencyInjection;
using Mistgate.Config;
using Mistgate.Updater.Infrastructure.Http;
using Mistgate.Updater.Installation;
using Mistgate.Updater.Protocol;
using Mistgate.Updater.Protocol.Enums;
using Mistgate.Updater.Protocol.Models;

namespace Mistgate.Updater.Tests.Infrastructure;

/// <summary>
/// The updater as the host registers it, over a temporary GameData folder (<see cref="InstalledVersion"/>, data revision 1, one table) and a
/// <see cref="FakeLiveService"/> in place of the network.
/// </summary>
public sealed class UpdaterHarness : IDisposable
{
    public const string InstalledVersion = "1.138.1";
    public const string InstalledSubPath = "resource/1/installed/";
    public const string InstalledRevision = "1";
    public const string TableName = "A.csv";
    public const string TableContent = "\"Id\",\"Name\"\n\"1\",\"one\"\n";

    public UpdaterHarness()
    {
        Data.Write("tables/REVISION", InstalledRevision + "\n");
        Data.Write($"tables/{TableName}", TableContent);
        Data.Write("navmesh/NAVIMESH_X.bin", "navmesh");
    }

    public TempDirectory Data { get; } = new();

    public FakeLiveService Live { get; } = new();

    public FixedProtocolVerifier Protocol { get; set; } =
        new(new ProtocolVerdict(ProtocolStatus.ClientUnavailable, "no client configured", []));

    public ServerConfig Config { get; } = new()
    {
        ClientVersions = [InstalledVersion],
        PatchSubPath = InstalledSubPath,
        PatchRootUrl = LiveFixture.CdnRoot,
        Updater = new UpdaterSettings
        {
            Enabled = true,
            EnvUrl = LiveFixture.EnvUrl,
            Attempts = 2,
            RequestTimeoutSeconds = 5,
        },
    };

    public InstallationLayout Layout => new(Data.Path);

    public async Task RunAsync()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddGameDataUpdater(Config.Updater, Data.Path);
        services.AddHttpClient<LiveHttpClient>().ConfigurePrimaryHttpMessageHandler(() => Live);
        services.AddTransient<IProtocolVerifier>(_ => Protocol);

        await using var provider = services.BuildServiceProvider();
        await provider.GetRequiredService<GameDataUpdater>().RunAtBootAsync(Config);
    }

    public void Dispose()
    {
        Data.Dispose();
    }
}
