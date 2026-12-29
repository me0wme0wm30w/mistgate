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
        var gameDataDir = OperatorConfiguration.GameDataDir;
        OperatorConfiguration.ApplyInstalledData(config, gameDataDir);

        var hasAdmin = await AdminAccountProbe.ExistsOfflineAsync(config);
        var problems = ReadinessCheck.Run(new ReadinessContext(config, gameDataDir, hasAdmin));

        foreach (var line in ReadinessReport.Lines(problems))
        {
            Console.WriteLine(line);
        }

        return ReadinessReport.IsReady(problems) ? Ready : NotReady;
    }
}
