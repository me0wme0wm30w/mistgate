
namespace Mistgate.Game.Combat.Spawning;

/// <summary>
/// One hand-made / captured spawn in GameData/spawns/*.json (a JSON array of these, camelCase).
/// Count/Radius are optional (default one monster exactly at x,y,z).
/// </summary>
public sealed record SpawnFileEntry(
    int StageId,
    int MonsterId,
    float X,
    float Y,
    float Z,
    float Yaw = 0,
    int RespawnSeconds = 10,
    int Count = 1,
    float Radius = 0);
