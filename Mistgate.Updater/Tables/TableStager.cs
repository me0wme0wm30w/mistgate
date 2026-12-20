using CUE4Parse.Encryption.Aes;
using Microsoft.Extensions.Logging;
using Mistgate.Config;
using Mistgate.Updater.Exceptions;
using Mistgate.Updater.Infrastructure.Http;
using Mistgate.Updater.Installation;
using Mistgate.Updater.Live.Models;
using Mistgate.Updater.Paks;
using Mistgate.Updater.Patches.Models;

namespace Mistgate.Updater.Tables;

/// <summary>
/// Builds the live release's tables in the staging folder. The table pak comes from <see cref="UpdaterSettings.LocalPaksDir"/> or
/// an earlier download when one verifies, otherwise from the CDN (resumable). Nothing outside staging and downloads is touched.
/// </summary>
public sealed class TableStager(LiveHttpClient http, UpdaterSettings settings, InstallationLayout layout, ILogger<TableStager> log)
{
    /// <summary>Stages the tables and returns file name -> md5 of the staged set.</summary>
    public async Task<IReadOnlyDictionary<string, string>> StageAsync(LiveRelease live, CancellationToken ct)
    {
        var key = PakKey.FromSettings(settings);
        var pakName = PatchLocation.TablePakName(live.DataInfo.Revision);
        var downloaded = Path.Combine(layout.Downloads, pakName);

        foreach (var candidate in ExistingCopies(pakName, downloaded))
        {
            try
            {
                return await ExtractAsync(candidate, key, live.DataInfo, ct);
            }
            catch (UpdateFailedException e)
            {
                log.LogWarning("updater: {Pak} not usable ({Reason}); downloading it", candidate, e.Message);
            }
        }

        Directory.CreateDirectory(layout.Downloads);
        await http.DownloadAsync(live.Location.TablePakUrl(live.DataInfo.Revision), downloaded, ct);

        return await ExtractAsync(downloaded, key, live.DataInfo, ct);
    }

    private IEnumerable<string> ExistingCopies(string pakName, string downloaded)
    {
        if (settings.LocalPaksDir.Length > 0 && File.Exists(Path.Combine(settings.LocalPaksDir, pakName)))
        {
            yield return Path.Combine(settings.LocalPaksDir, pakName);
        }

        if (File.Exists(downloaded))
        {
            yield return downloaded;
        }
    }

    private async Task<IReadOnlyDictionary<string, string>> ExtractAsync(string pakPath, FAesKey key, DataInfo info, CancellationToken ct)
    {
        var target = layout.Staged(InstallationLayout.TablesName);
        if (Directory.Exists(target))
        {
            Directory.Delete(target, recursive: true);
        }

        using var pak = PakOpener.OpenLocal(pakPath, key);
        var tables = await TableExtractor.ExtractAsync(pak, info, target, ct);

        log.LogInformation("updater: staged {Count} tables of data revision {Revision} from {Pak}", tables.Count, info.Revision, pakPath);

        return tables;
    }
}
