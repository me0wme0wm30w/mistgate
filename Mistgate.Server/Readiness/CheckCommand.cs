using Mistgate.Config;
using Mistgate.Server.Setup;

namespace Mistgate.Server.Readiness;

/// <summary>
/// <c>Mistgate.Server check [--Mistgate:Key=value ...]</c>: prints the startup checklist (<see cref="ReadinessCheck"/>) for the
/// settings and game data the server would use, then exits: 0 when ready, 1 when not. Starts nothing and changes nothing.
/// </summary>
public static class CheckCommand
{
    public const string Name = "check";

    private const int Ready = 0;
    private const int NotReady = 1;

    public static async Task<int> RunAsync(string[] args)
    {
        var config = OperatorConfiguration.Read(Directory.GetCurrentDirectory(), args);

        return await PrintAsync(config, OperatorConfiguration.GameDataDir, Console.Out) ? Ready : NotReady;
    }

    /// <summary>Prints the checklist for <paramref name="config"/> as the server would see it at boot. Returns whether it is ready.</summary>
    public static async Task<bool> PrintAsync(ServerConfig config, string gameDataDir, TextWriter output)
    {
        OperatorConfiguration.ApplyInstalledData(config, gameDataDir);

        var hasAdmin = await AdminAccountProbe.ExistsOfflineAsync(config);
        var problems = ReadinessCheck.Run(new ReadinessContext(config, gameDataDir, hasAdmin));

        foreach (var line in ReadinessReport.Lines(problems))
        {
            output.WriteLine(line);
        }

        return ReadinessReport.IsReady(problems);
    }
}
