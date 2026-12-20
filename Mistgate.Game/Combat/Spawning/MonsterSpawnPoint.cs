namespace Mistgate.Game.Combat.Spawning;

/// <summary>
/// Where a group of monsters lives: <paramref name="Count"/> of <paramref name="MonsterId"/> within a radius.
/// <paramref name="Inert"/> monsters stand where they are put and act only through the content that placed them (no
/// roaming, chasing or attack rotation of their own); <paramref name="Invulnerable"/> ones take no damage.
/// </summary>
public sealed record MonsterSpawnPoint(
    int StageId,
    int MonsterId,
    float X,
    float Y,
    float Z,
    float Radius,
    int Count,
    TimeSpan Respawn,
    string Source,
    float? Yaw = null,
    bool Inert = false,
    bool Invulnerable = false)
{
    /// <summary>A respawn time that never comes: the monster is brought back by its script, never on its own.</summary>
    public static readonly TimeSpan NoRespawn = TimeSpan.FromDays(3650);
}
