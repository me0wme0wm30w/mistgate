namespace Mistgate.Game.Objects;

/// <summary>Where one world object stands in a stage and how long it stays gone after its last use.</summary>
public sealed record ObjectSpawnPoint(
    int StageId,
    int ObjectId,
    float X,
    float Y,
    float Z,
    float Yaw,
    int RespawnSeconds,
    string Source);
