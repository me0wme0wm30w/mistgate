using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Mistgate.Config;
using Mistgate.Updater.Exceptions;
using Mistgate.Updater.Installation;

namespace Mistgate.Updater;

/// <summary>
/// The host's entry point: runs one update before any game data is loaded (when <see cref="UpdaterSettings.Enabled"/>), within
/// <see cref="UpdaterSettings.TimeoutMinutes"/>, then makes the config announce what is installed. It never throws: whatever goes
/// wrong is logged and the server boots on the data it has.
/// </summary>
public sealed class GameDataUpdater(
    ReleaseInstaller installer,
    InstalledDataStore store,
    UpdaterSettings settings,
    ILogger<GameDataUpdater> log)
{
    public async Task RunAtBootAsync(ServerConfig cfg)
    {
        if (!settings.Enabled)
        {
            return;
        }

        if (settings.EnvUrl.Length == 0)
        {
            log.LogWarning("updater: Mistgate:Updater:EnvUrl is not set; serving the installed data");
            return;
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(Math.Max(1, settings.TimeoutMinutes)));
        var watch = Stopwatch.StartNew();

        try
        {
            await installer.RunAsync(cfg, timeout.Token);
            log.LogInformation("updater: done in {Seconds:0.0} s", watch.Elapsed.TotalSeconds);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            log.LogWarning("updater: gave up after {Minutes} min; serving the installed data", settings.TimeoutMinutes);
        }
        catch (UpdateFailedException e)
        {
            log.LogWarning("updater: {Reason}; serving the installed data", e.Message);
        }
        catch (Exception e)
        {
            // a boot-time helper: no failure of it may keep the server from starting
            log.LogError(e, "updater: failed; serving the installed data");
        }

        ApplyInstalled(cfg);
    }

    private void ApplyInstalled(ServerConfig cfg)
    {
        try
        {
            if (store.Load() is not { } installed)
            {
                return;
            }

            ServerConfigOverrides.Apply(cfg, installed);
            log.LogInformation(
                "updater: serving client {Version}, data revision {Revision}, patch path {Path}",
                installed.ClientVersion,
                installed.DataRevision,
                installed.PatchSubPath);
        }
        catch (UpdateFailedException e)
        {
            log.LogWarning("updater: {Reason}; the configured client versions and patch path stay", e.Message);
        }
    }
}
