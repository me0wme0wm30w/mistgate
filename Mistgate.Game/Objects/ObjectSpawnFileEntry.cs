namespace Mistgate.Game.Objects;

/// <summary>
/// One hand-made / captured object spawn in GameData/spawns/objects/*.json (JSON array, camelCase):
/// {"stageId":101003010,"objectId":350201101,"x":8293,"y":7181,"z":2425,"yaw":0,"respawnSeconds":60}.
/// A stage present in any file uses only its file spawns.
/// </summary>
public sealed record ObjectSpawnFileEntry(
    int StageId,
    int ObjectId,
    float X,
    float Y,
    float Z,
    float Yaw = 0,
    int RespawnSeconds = 60);
