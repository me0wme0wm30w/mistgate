using Microsoft.Extensions.Logging;
using Mistgate.Game.Buffs;
using Mistgate.Game.Combat;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Tournament;

/// <summary>
/// What happens on a tournament battlefield while it is fought:
/// <list type="bullet">
/// <item>territories (GUILD_TOURNAMENT_TERRITORY) taken by holding them (Territory_SearchRange / MaxPoint / AddPoint,
/// 1 point per second; a contested point falls back) or by killing their monster (type 2); GetScoreId once, KeepScoreId
/// per second held;</item>
/// <item>buff monsters (GUILD_TOURNAMENT_MONSTER) OpenTimeSecond into the battle for DeleteTimeSecond, GetScoreId and
/// BuffMonster_RewardBuffId for the killer's guild;</item>
/// <item>tactic points: TacticPointRestore per second up to MaxTacticPoint (+ TacticPoint_Death / _Kill /
/// _BuffMonster);</item>
/// <item>called game: CalledGameScore reached, or after CalledGameTimeSecond a CalledGameScoreDifference lead.</item>
/// </list>
/// </summary>
public sealed class GuildTournamentFieldService(
    GuildWarService wars,
    GuildWarBattlefieldService battlefields,
    GuildTournamentEntryService entries,
    BuffRegistry buffs,
    ILogger<GuildTournamentFieldService> log)
{
    /// <summary>Tactic / guild points are pushed every this many seconds.</summary>
    private const int PointPushSeconds = 10;

    /// <summary>A territory monster stands again this long after it was taken (for the other team to retake).</summary>
    private const int TerritoryRespawnSeconds = 30;

    private GameTables Data => entries.Data;

    private readonly TournamentTerritories _territories = new(entries, log);

    /// <summary>Fighting starts: territories (monster ones spawn), tactic points from 0.</summary>
    public async Task OnBattleStartAsync(GuildWarBattle battle)
    {
        foreach (var row in Data.Table("GUILD_TOURNAMENT_TERRITORY").Rows)
        {
            var territory = _territories.Create(battle, row);

            if (territory.MonsterId > 0)
            {
                await battlefields.AddObjectiveAsync(battle, territory);
            }
            else
            {
                lock (battle.Sync)
                {
                    battle.Objectives.Add(territory);
                }
            }
        }

        foreach (var guildId in battle.Guilds.Keys)
        {
            battle.TacticPoints[guildId] = 0;
        }
    }

    public async Task TickAsync(GuildWarBattle battle, long now)
    {
        await RestoreTacticPointsAsync(battle, now);
        await _territories.HoldAsync(battle);
        await BuffMonstersAsync(battle, now);
        await CheckCalledGameAsync(battle, now);
    }

    /// <summary>A territory monster (type 2) or a buff monster fell.</summary>
    public async Task OnObjectiveKilledAsync(
        GuildWarBattle battle,
        GuildWarObjective objective,
        PlayerEntity killer,
        long guildId)
    {
        if (guildId == 0 || !battle.Guilds.ContainsKey(guildId))
        {
            return;
        }

        var user = battle.User(killer.CharacterId, killer.Name, guildId, killer.ClassId);

        if (objective.Role == GuildWarObjectiveRole.Territory)
        {
            await _territories.CaptureAsync(battle, objective, guildId, [killer]);
            user.Add(0, 0, 1, UnixTime.Now);
            objective.RespawnAt = UnixTime.Now + TerritoryRespawnSeconds;

            return;
        }

        battle.AddScore(guildId, objective.GetScore);
        user.Add(0, 0, (uint)Math.Max(1, objective.GetScore), UnixTime.Now);
        await AddTacticPointAsync(battle, guildId, Info0("TacticPoint_BuffMonster"));

        var monster = Data.Table("GUILD_TOURNAMENT_MONSTER").Find("MonsterId", objective.MonsterId);
        var buffId = monster?.Int("BuffMonster_RewardBuffId") ?? 0;

        if (buffId <= 0)
        {
            return;
        }

        foreach (var player in GuildPlayers(battle, guildId))
        {
            await buffs.AttachAsync(BuffRegistry.Player(player.CharacterId), buffId, 1, zoneUid: battle.Zone.Uid, roll: false);
        }
    }

    /// <summary>
    /// PvP kill: PlayerKill_ScoreId for the killer and its guild, tactic points TacticPoint_Death / TacticPoint_Kill.
    /// </summary>
    public async Task OnPlayerKillAsync(GuildWarBattle battle, PlayerEntity killer, long killerGuild, long victimGuild)
    {
        var points = entries.ScoreValue(Info0("PlayerKill_ScoreId"));

        battle.User(killer.CharacterId, killer.Name, killerGuild, killer.ClassId).Add((uint)points, 0, 0, UnixTime.Now);
        battle.AddScore(killerGuild, points);

        await AddTacticPointAsync(battle, victimGuild, Info0("TacticPoint_Death"));
        await AddTacticPointAsync(battle, killerGuild, Info0("TacticPoint_Kill"));
    }

    public async Task AddTacticPointAsync(GuildWarBattle battle, long guildId, int points)
    {
        if (guildId == 0 || points == 0 || !battle.Guilds.ContainsKey(guildId))
        {
            return;
        }

        var max = Info0("MaxTacticPoint");
        var total = battle.TacticPoints.AddOrUpdate(
            guildId,
            Math.Min(max, points),
            (_, current) => Math.Min(max, current + points));

        await SendTacticPointsAsync(battle, guildId, total);
    }

    public static List<PlayerEntity> GuildPlayers(GuildWarBattle battle, long guildId)
    {
        return battle.Zone.Players.Values
            .Where(player => battle.Users.TryGetValue(player.CharacterId, out var user) && user.GuildId == guildId)
            .ToList();
    }

    public static async Task SendGuildAsync(
        GuildWarBattle battle,
        long guildId,
        PacketType id,
        Google.Protobuf.IMessage message)
    {
        foreach (var player in GuildPlayers(battle, guildId))
        {
            await player.SendToAsync(id, message);
        }
    }

    private int Info0(string column) => entries.Info0(column);


    private async Task RestoreTacticPointsAsync(GuildWarBattle battle, long now)
    {
        var restore = Info0("TacticPointRestore");
        var max = Info0("MaxTacticPoint");

        foreach (var guildId in battle.Guilds.Keys)
        {
            battle.TacticPoints.AddOrUpdate(
                guildId,
                Math.Min(max, restore),
                (_, current) => Math.Min(max, current + restore));
        }

        if ((now - battle.BattleAt) % PointPushSeconds != 0)
        {
            return;
        }

        foreach (var guildId in battle.Guilds.Keys)
        {
            await SendTacticPointsAsync(battle, guildId, battle.TacticPoints.GetValueOrDefault(guildId));
            await TournamentTerritories.SendGuildPointAsync(battle, guildId);
        }
    }


    /// <summary>
    /// GUILD_TOURNAMENT_MONSTER: appear OpenTimeSecond into the battle, leave after DeleteTimeSecond.
    /// </summary>
    private async Task BuffMonstersAsync(GuildWarBattle battle, long now)
    {
        var elapsed = now - battle.BattleAt;

        foreach (var row in Data.Table("GUILD_TOURNAMENT_MONSTER").Rows)
        {
            var openAt = row.Long("OpenTimeSecond");
            var lifetime = row.Long("DeleteTimeSecond");

            if (elapsed == openAt)
            {
                await SpawnBuffMonsterAsync(battle, row, now);
            }
            else if (lifetime > 0 && elapsed == openAt + lifetime)
            {
                await DespawnBuffMonsterAsync(battle, row.Int("MonsterId"));
            }
        }
    }

    private async Task DespawnBuffMonsterAsync(GuildWarBattle battle, int monsterId)
    {
        var live = battle.Objectives.FirstOrDefault(objective =>
            objective.MonsterId == monsterId && !objective.Destroyed);
        if (live is null || live.MonsterUid == 0)
        {
            return;
        }

        await battlefields.DespawnAsync(battle, live.MonsterUid);
        live.Destroyed = true;
    }

    private async Task SpawnBuffMonsterAsync(GuildWarBattle battle, CsvRow row, long now)
    {
        var monsterId = row.Int("MonsterId");
        var location = GuildWarSpots.Xyz(row["MonsterLocation"]);

        await battlefields.AddObjectiveAsync(battle, new GuildWarObjective
        {
            Role = GuildWarObjectiveRole.Guardian,
            MonsterId = monsterId,
            Tid = row.Int("GenGroup"),
            Spawn = GuildWarSpots.Point(battle.StageId, monsterId, location[0], location[1], location[2]),
            GetScore = entries.ScoreValue(row.Int("GetScoreId")),
        });

        var notice = new GAME_CLIENT_NTF_GUILD_TOURNAMENT_BUFF_MONSTER_LIFE_INFO
        {
            GuildTournamentBuffMonsterLifeInfo = new _guild_tournament_buff_monster_life_info
            {
                GenGroup = row.Int("GenGroup"),
                MonsterTid = monsterId,
                GenTime = (ulong)now,
                DeleteTime = (ulong)(now + row.Long("DeleteTimeSecond")),
            },
        };

        await battle.Zone.SendAllAsync(PacketType.GameClientNtfGuildTournamentBuffMonsterLifeInfo, notice);
    }

    private async Task CheckCalledGameAsync(GuildWarBattle battle, long now)
    {
        var scores = battle.Guilds.Keys
            .Select(guildId => (Guild: guildId, Score: battle.GuildScore.GetValueOrDefault(guildId)))
            .OrderByDescending(entry => entry.Score)
            .ToList();

        if (scores.Count != 2)
        {
            return;
        }

        var (leader, trailer) = (scores[0], scores[1]);

        if (!IsCalledGame(leader.Score, leader.Score - trailer.Score, now - battle.BattleAt))
        {
            return;
        }

        battle.WinnerGuildId = leader.Guild;

        var notice = new WORLD_CLIENT_NTF_GUILD_TOURNAMENT_CALLED_GAME
        {
            WinGuildUid = (ulong)leader.Guild,
            LoseGuildUid = (ulong)trailer.Guild,
        };

        await battle.Zone.SendAllAsync(PacketType.WorldClientNtfGuildTournamentCalledGame, notice);

        log.LogInformation("tournament: battle {Id} called game ({A} vs {B})", battle.Id, leader.Score, trailer.Score);

        await wars.EndBattleAsync(battle, leader.Guild);
    }

    private bool IsCalledGame(long leaderScore, long lead, long elapsed)
    {
        var scoreLimit = Info0("CalledGameScore");
        if (scoreLimit > 0 && leaderScore >= scoreLimit)
        {
            return true;
        }

        if (elapsed < Info0("CalledGameTimeSecond"))
        {
            return false;
        }

        var requiredLead = Info0("CalledGameScoreDifference");

        return requiredLead > 0 && lead >= requiredLead;
    }

    private static Task SendTacticPointsAsync(GuildWarBattle battle, long guildId, int points)
    {
        var notice = new GAME_CLIENT_NTF_GUILD_TOURNAMENT_SKILL_POINT_ADD { SkillPoint = points };

        return SendGuildAsync(battle, guildId, PacketType.GameClientNtfGuildTournamentSkillPointAdd, notice);
    }
}
