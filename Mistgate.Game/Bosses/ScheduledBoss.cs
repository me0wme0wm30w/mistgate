using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.World;

namespace Mistgate.Game.Bosses;

/// <summary>A boss placed by its schedule in one zone, from its appearance until it is killed or leaves.</summary>
public sealed class ScheduledBoss
{
    /// <summary>A scheduled boss never respawns on its own: its schedule brings it back.</summary>
    public static readonly TimeSpan NoRespawn = MonsterSpawnPoint.NoRespawn;

    public required BossSchedule Schedule { get; init; }
    public required Zone Zone { get; init; }
    public required MonsterEntity Monster { get; init; }

    /// <summary>When it leaves if still alive (UTC); null = it stays until killed.</summary>
    public DateTime? LeavesAt { get; init; }

    /// <summary>Its end (death or leaving) was announced.</summary>
    public bool Ended { get; set; }

    public bool Alive => !Ended && !Monster.Dead;
}
