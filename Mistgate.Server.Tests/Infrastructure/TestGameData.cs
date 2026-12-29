using System.Reflection;

namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>
/// The operator's game data the data-driven tests read in place: Mistgate.Server/GameData in the source tree (stamped into
/// the test assembly by the project file). A fresh clone has none, and the tests that need it are skipped
/// (<see cref="GameDataFactAttribute"/>, <see cref="GameDataTheoryAttribute"/>).
/// </summary>
public static class TestGameData
{
    /// <summary>Tables every data-driven test needs: the server cannot start without them.</summary>
    private static readonly string[] RequiredTables = ["CLASS_CREATE.csv", "STAGE.csv"];

    public static string Directory { get; } = SourceDirectory();

    public static bool IsPresent { get; } =
        RequiredTables.All(table => File.Exists(Path.Combine(Directory, "tables", table)));

    /// <summary>Why a data-driven test is skipped, or null when the data is present.</summary>
    public static string? SkipReason => IsPresent
        ? null
        : $"game data not present in {Directory} (tables/); see docs/setup.md";

    private static string SourceDirectory()
    {
        var metadata = typeof(TestGameData).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "GameDataDir");

        return metadata.Value ?? throw new InvalidOperationException("GameDataDir assembly metadata missing");
    }
}
