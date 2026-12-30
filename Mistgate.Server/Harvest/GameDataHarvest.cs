using Mistgate.Config;
using Mistgate.Server.Readiness;
using Mistgate.Updater;
using Mistgate.Updater.Exceptions;
using Mistgate.Updater.Installation;
using Mistgate.Updater.Paks;

namespace Mistgate.Server.Harvest;

/// <summary>
/// Fills GameData once, in the foreground: runs the client data updater with the navmesh build on, also completing the navmesh
/// files missing on disk when the tables are current. Ctrl+C stops it; whatever it had not swapped in yet is dropped.
/// </summary>
public static class GameDataHarvest
{
    public static async Task<bool> RunAsync(ServerConfig config, string gameDataDir, TextWriter output)
    {
        var settings = config.Updater;
        settings.Enabled = true;
        settings.NavMesh = true;

        if (!CanStart(config, output))
        {
            return false;
        }

        output.WriteLine($"harvest: downloading the game data of the live game into {gameDataDir} (this takes a while)");

        await using var services = BuildServices(settings, gameDataDir);
        using var stop = new CancellationTokenSource();
        ConsoleCancelEventHandler onCancel = (_, e) =>
        {
            e.Cancel = true;
            stop.Cancel();
        };
        Console.CancelKeyPress += onCancel;

        try
        {
            await services.GetRequiredService<ReleaseInstaller>().RunAsync(config, stop.Token, completeNavMesh: true);
            return true;
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            output.WriteLine("harvest: stopped; the game data stays as it was");
            return false;
        }
        catch (UpdateFailedException e)
        {
            output.WriteLine($"harvest: failed: {e.Message}");
            return false;
        }
        finally
        {
            Console.CancelKeyPress -= onCancel;
        }
    }

    private static bool CanStart(ServerConfig config, TextWriter output)
    {
        if (config.Updater.EnvUrl.Length == 0)
        {
            output.WriteLine(
                "harvest: Mistgate:Updater:EnvUrl is not set: pass --client <client install folder> to setup, or set it to the "
                + "official bootstrap document URL (docs/setup.md, section 3)");
            return false;
        }

        if (config.ClientVersions.Count == 0 || ReadinessCheck.IsUnset(config.ClientVersions[0]))
        {
            output.WriteLine("harvest: Mistgate:ClientVersions is empty: run setup --client <client install folder> first");
            return false;
        }

        try
        {
            PakKey.FromSettings(config.Updater);
            return true;
        }
        catch (Exception e) when (e is UpdateFailedException or IOException or UnauthorizedAccessException)
        {
            output.WriteLine($"harvest: {e.Message}");
            return false;
        }
    }

    private static ServiceProvider BuildServices(UpdaterSettings settings, string gameDataDir)
    {
        var services = new ServiceCollection();
        services.AddLogging(logging => logging
            .AddFilter("System.Net.Http", LogLevel.Warning)
            .AddFilter("Polly", LogLevel.Warning)
            .AddSimpleConsole(console =>
            {
                console.SingleLine = true;
                console.TimestampFormat = "HH:mm:ss ";
            }));
        services.AddGameDataUpdater(settings, gameDataDir);

        return services.BuildServiceProvider();
    }
}
