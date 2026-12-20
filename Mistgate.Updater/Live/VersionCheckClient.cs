using System.Globalization;
using Microsoft.Extensions.Logging;
using Mistgate.Config;
using Mistgate.Updater.Infrastructure.Http;
using Mistgate.Updater.Infrastructure.Json;
using Mistgate.Updater.Live.Enums;
using Mistgate.Updater.Live.Models;
using Mistgate.Updater.Patches.Models;

namespace Mistgate.Updater.Live;

/// <summary>
/// Posts the version check a client of a given version would post. The live service answers "Invalid version" for a store whose
/// build is not registered yet, so the configured store is tried first, then Google Play and the App Store; they share one patch path.
/// </summary>
public sealed class VersionCheckClient(LiveHttpClient http, UpdaterSettings settings, ILogger<VersionCheckClient> log)
{
    /// <summary>The patch location the service hands <paramref name="version"/>, or null when no store accepts that version.</summary>
    public async Task<PatchLocation?> CheckAsync(string serviceUrl, ClientVersion version, CancellationToken ct)
    {
        foreach (var store in StoreOrder())
        {
            var request = new VersionCheckRequest(version.ToString(), ((int)store).ToString(CultureInfo.InvariantCulture), "", "");
            var response = await http.PostJsonAsync(
                serviceUrl,
                request,
                UpdaterJson.Default.VersionCheckRequest,
                UpdaterJson.Default.VersionCheckResponse,
                ct);

            if (response is { Code: VersionCheckResponse.Success, Data: { } data })
            {
                log.LogInformation("updater: version check {Version} ({Store}): patch path {Path}", version, store, data.PatchSubPath);

                return new PatchLocation(data.PatchRootUrl, data.PatchSubPath);
            }

            log.LogInformation("updater: version check {Version} ({Store}): {Code} {Message}", version, store, response.Code, response.Msg);
        }

        return null;
    }

    private IEnumerable<StoreType> StoreOrder()
    {
        var configured = settings.StoreType.Replace("_", "");
        var first = Enum.TryParse<StoreType>(configured, ignoreCase: true, out var parsed) ? parsed : StoreType.Xsolla;

        return new[] { first, StoreType.GooglePlay, StoreType.AppleStore }.Distinct();
    }
}
