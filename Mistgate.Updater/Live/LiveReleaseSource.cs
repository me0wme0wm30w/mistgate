using Microsoft.Extensions.Logging;
using Mistgate.Config;
using Mistgate.Updater.Exceptions;
using Mistgate.Updater.Infrastructure.Http;
using Mistgate.Updater.Infrastructure.Json;
using Mistgate.Updater.Live.Models;
using Mistgate.Updater.Patches.Models;

namespace Mistgate.Updater.Live;

/// <summary>
/// Finds what the live game serves, the way a client discovers it: the bootstrap document gives the production version-check URL (the one the
/// installed version uses); the newest version listed there that the service accepts is the live one; its patch location holds the
/// table manifest and the content manifest.
/// </summary>
public sealed class LiveReleaseSource(
    LiveHttpClient http,
    VersionCheckClient versionCheck,
    UpdaterSettings settings,
    ILogger<LiveReleaseSource> log)
{
    public async Task<LiveRelease> GetAsync(ClientVersion installed, CancellationToken ct)
    {
        var env = await http.GetJsonAsync(settings.EnvUrl, UpdaterJson.Default.EnvDocument, ct);

        var serviceUrl = env.ServiceUrlFor(installed)
            ?? throw new UpdateFailedException($"{settings.EnvUrl} lists no setting for the installed client {installed}");

        foreach (var version in env.VersionsServedBy(serviceUrl).Where(v => v >= installed))
        {
            if (await versionCheck.CheckAsync(serviceUrl, version, ct) is not { } location)
            {
                continue;
            }

            var dataInfo = await http.GetJsonAsync(location.DataInfoUrl, UpdaterJson.Default.DataInfo, ct);
            var paks = await GetManifestAsync(location, ct);

            log.LogInformation(
                "updater: live client {Version}, data revision {Revision}, {Paks} content paks",
                version,
                dataInfo.Revision,
                paks.Count);

            return new LiveRelease(version, location, dataInfo, paks);
        }

        throw new UpdateFailedException($"the live service accepts no client version from {installed} up");
    }

    /// <summary>The content paks listed under a patch location (also used for the installed location's own manifest).</summary>
    public async Task<IReadOnlyList<PatchFile>> GetManifestAsync(PatchLocation location, CancellationToken ct)
    {
        var manifest = await http.GetJsonAsync(location.ManifestUrl, UpdaterJson.Default.PatchInfoDocument, ct);

        return manifest.PatchInfos.Files();
    }
}
