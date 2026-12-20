using Mistgate.Game.Combat.Spawning;

namespace Mistgate.Game.GuildWars;

/// <summary>A war objective on a battlefield: the monster standing for it, who holds it and its capture progress.</summary>
public sealed class GuildWarObjective
{
    public required GuildWarObjectiveRole Role { get; init; }
    public required int MonsterId { get; init; }

    /// <summary>Where it stands (respawned there when retaken).</summary>
    public required MonsterSpawnPoint Spawn { get; init; }

    /// <summary>Table id of the objective (territory id, sabuk round id, altar id...).</summary>
    public int Tid { get; init; }

    /// <summary>Live monster uid (0 = not spawned / destroyed).</summary>
    public ulong MonsterUid { get; set; }
    public long OwnerGuildId { get; set; }
    public long OwnedSince { get; set; }

    /// <summary>Camp that owns it by design (siege defense gate = 1, offense weapon = 2; 0 = neutral).</summary>
    public int Camp { get; init; }

    /// <summary>Presence capture (tournament territories): radius (cm), points to take it, points per second.</summary>
    public float Range { get; init; }
    public int MaxPoint { get; init; }
    public int AddPoint { get; init; } = 1;

    /// <summary>Capture progress and the guild it is for.</summary>
    public int Point { get; set; }
    public long PointGuildId { get; set; }

    /// <summary>Guild score for taking / per second of holding it (GUILD_TOURNAMENT_SCORE GetScoreId / KeepScoreId).</summary>
    public int GetScore { get; init; }
    public int KeepScore { get; init; }

    /// <summary>Unix seconds when it respawns (destroyed outposts / buff monsters; 0 = no respawn pending).</summary>
    public long RespawnAt { get; set; }
    public long RespawnSeconds { get; init; }
    public bool Destroyed { get; set; }
}
