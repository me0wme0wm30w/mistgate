using System.Collections.Concurrent;
using Mistgate.Game.Warp;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars;

/// <summary>
/// One live war battlefield: a tournament match, a sabuk round field, a siege, a plunder, a strong point / dark altar fight.
/// Battlefield stages (tournament 201700010, siege 101, sabuk 201-221, plunder 3010) run as their own instance zone
/// (<see cref="Instanced"/>); strong points and dark altars are fought on the shared field zone of their stage.
/// </summary>
public sealed class GuildWarBattle
{
    public required long Id { get; init; }
    public required GuildWarKind Kind { get; init; }
    public required int SiteId { get; init; }
    public required int Round { get; init; }

    /// <summary>World whose guilds fight (0 = cross-server: every world, the Domination server's sabuk / world-war tournament).</summary>
    public int WorldId { get; init; }
    public required int StageId { get; init; }
    public required Zone Zone { get; init; }
    public bool Instanced { get; init; }

    /// <summary>Tournament match index / sabuk round table id (GUILD_WAR_SABUK_ROUND.SabukRoundId).</summary>
    public int Slot { get; init; }
    public long Cycle { get; init; }

    /// <summary>Cycle key the results are stored under (operator runs negated so they never collide with scheduled cycles).</summary>
    public long ResultCycle => Forced ? -Cycle : Cycle;
    public GuildWarPhase Phase { get; set; } = GuildWarPhase.Ready;
    public long BattleAt { get; set; }
    public long EndsAt { get; set; }
    public bool Forced { get; init; }

    /// <summary>Guilds allowed in and their camp (1 = defense / team 1, 2 = offense / team 2; 0 = free for all).</summary>
    public ConcurrentDictionary<long, int> Guilds { get; } = new();

    /// <summary>Open battlefields (sabuk R1, strong points, dark altars) admit any guild; the others only <see cref="Guilds"/>.</summary>
    public bool OpenEntry { get; init; }
    public ConcurrentDictionary<long, long> GuildScore { get; } = new();
    public ConcurrentDictionary<long, GuildWarUserScore> Users { get; } = new();

    /// <summary>Objectives by tid-independent key (monster uid once spawned).</summary>
    public List<GuildWarObjective> Objectives { get; } = [];

    /// <summary>Entry spots per camp (camp 0 = everyone).</summary>
    public Dictionary<int, WarpTarget> Entries { get; } = new();

    /// <summary>Guild holding the main objective (sabuk capture, strong point win target, siege castle) and since when.</summary>
    public long HolderGuildId { get; set; }
    public long HolderSince { get; set; }

    /// <summary>Tournament tactic points per guild (skills cost) and last use per guild+skill.</summary>
    public ConcurrentDictionary<long, int> TacticPoints { get; } = new();
    public ConcurrentDictionary<(long Guild, int Skill), long> SkillUsedAt { get; } = new();

    /// <summary>Open tournament summons (skill type 3) per guild: where, until when (unix s), warp radius.</summary>
    public ConcurrentDictionary<long, (_vector3 At, long Until, float Radius)> Summons { get; } = new();
    public long WinnerGuildId { get; set; }

    /// <summary>The war's main objective was destroyed (dark altar: the altar fell and has to regenerate).</summary>
    public bool ObjectiveDestroyed { get; set; }

    public bool Settled { get; set; }
    public object Sync { get; } = new();

    public bool Fighting => Phase == GuildWarPhase.Battle;

    public GuildWarUserScore User(long characterId, string name, long guildId, int classId = 0) =>
        Users.GetOrAdd(characterId, _ => new GuildWarUserScore
        {
            CharacterId = characterId,
            Name = name,
            GuildId = guildId,
            Camp = CampOf(guildId),
            ClassId = classId,
        });

    public int CampOf(long guildId) => Guilds.GetValueOrDefault(guildId);

    public void AddScore(long guildId, long points)
    {
        if (guildId == 0 || points == 0)
        {
            return;
        }

        GuildScore.AddOrUpdate(guildId, points, (_, v) => v + points);
    }

    public GuildWarObjective? ObjectiveOf(ulong monsterUid)
    {
        lock (Sync)
        {
            return Objectives.FirstOrDefault(o => o.MonsterUid == monsterUid && monsterUid != 0);
        }
    }

    /// <summary>The top fighter (most points, earliest first point).</summary>
    public GuildWarUserScore? Mvp(long guildId = 0) =>
        Users.Values
            .Where(u => guildId == 0 || u.GuildId == guildId)
            .Where(u => u.Total > 0)
            .OrderByDescending(u => u.Total)
            .ThenBy(u => u.FirstScoreAt)
            .FirstOrDefault();
}
