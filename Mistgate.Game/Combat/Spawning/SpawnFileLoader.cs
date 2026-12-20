using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Mistgate.Game.Combat.Spawning;

/// <summary>
/// Reads real spawn lists from GameData/spawns/*.json. A stage present in any file uses only its file spawns
/// (they override the generated quest spawns for that stage).
/// </summary>
public static class SpawnFileLoader
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static List<MonsterSpawnPoint> Load(string tablesDir, ILogger log)
    {
        var gameDataDir = Path.GetDirectoryName(tablesDir.TrimEnd('/', '\\')) ?? tablesDir;
        var spawnsDir = Path.Combine(gameDataDir, "spawns");
        var result = new List<MonsterSpawnPoint>();

        if (!Directory.Exists(spawnsDir))
        {
            return result;
        }

        foreach (var file in Directory.GetFiles(spawnsDir, "*.json"))
        {
            try
            {
                var entries = JsonSerializer.Deserialize<List<SpawnFileEntry>>(File.ReadAllText(file), Json) ?? [];
                var source = Path.GetFileName(file);

                result.AddRange(entries
                    .Where(entry => entry.StageId > 0 && entry.MonsterId > 0)
                    .Select(entry => ToSpawnPoint(entry, source)));
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "monsters: bad spawn file {File}", file);
            }
        }

        return result;
    }

    private static MonsterSpawnPoint ToSpawnPoint(SpawnFileEntry entry, string source) => new(
        entry.StageId,
        entry.MonsterId,
        entry.X,
        entry.Y,
        entry.Z,
        Math.Max(0, entry.Radius),
        Math.Max(1, entry.Count),
        TimeSpan.FromSeconds(Math.Max(1, entry.RespawnSeconds)),
        source,
        entry.Yaw);
}
