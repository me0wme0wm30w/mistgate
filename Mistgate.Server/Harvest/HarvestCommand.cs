using Mistgate.Server.Readiness;
using Mistgate.Server.Setup;

namespace Mistgate.Server.Harvest;

/// <summary>
/// <c>Mistgate.Server harvest [--Mistgate:Key=value ...]</c>: downloads the game data tables and builds the navmesh of the live
/// game into GameData once (<see cref="GameDataHarvest"/>), with the updater settings of appsettings.local.json (written by
/// setup --pak-key-file), then prints the startup checklist and exits: 0 when the data was harvested, 1 when not.
/// </summary>
public static class HarvestCommand
{
    public const string Name = "harvest";

    private const int Succeeded = 0;
    private const int Failed = 1;
    private const int UsageError = 2;

    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Any(arg => !arg.StartsWith("--Mistgate:", StringComparison.OrdinalIgnoreCase)))
        {
            Console.Error.WriteLine("usage: Mistgate.Server harvest [--Mistgate:Key=value ...]");
            return UsageError;
        }

        var config = OperatorConfiguration.Read(Directory.GetCurrentDirectory(), args);
        var gameDataDir = OperatorConfiguration.GameDataDir;

        var harvested = await GameDataHarvest.RunAsync(config, gameDataDir, Console.Out);
        await CheckCommand.PrintAsync(config, gameDataDir, Console.Out);

        return harvested ? Succeeded : Failed;
    }
}
