using Microsoft.Extensions.Logging;
using Mistgate.Domain.GuildWars;
using Mistgate.Game.Buffs;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Dominions;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Game.Guilds;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Sabuk;

/// <summary>
/// Sabuk castle war (GUILD_WAR_SABUK / GUILD_WAR_SABUK_ROUND / _REWARD), a Domination-server (cross-world) war in three rounds:
/// <list type="bullet">
/// <item>R1: 8 fields open to every guild; R2: 4 fields for the guilds holding an R1 field (R2_NeedOwnStageId); R3: the castle for
/// the R2 holders, each in its own camp (R3Camp0N, by the R2 stage it holds).</item>
/// <item>Each field: the capture monster (CaptureMonsterId) - its killer's guild holds the field and it stands again for that guild;
/// the guild holding it when R*_RunTimeMinute ends wins the field. Outposts (OutPostMonsterId / R3Camp0N_OutPostMonsterId) are
/// respawn points taken by killing them (OutPostCooltimeSec); buff monsters (GuardianMonsterId) appear BuffMonster_OpenTimeSec
/// into the battle and come back BuffMonster_RegenTimeSec after a kill, buffing the killer's guild (BuffMonster_RewardBuffId).</item>
/// <item>Rewards: R*_WinRewardId / R*_LoseRewardId / R*_MVPRewardId (GUILD_WAR_SABUK_REWARD mails), R*_WinRewardGuildMoneyId01 x
/// Cnt01 to the winning guild; R3's winner owns dominion R3_WinRewardDominionId (the Sabuk castle) with R3_DominionGetMailId /
/// R3_DominionReturnMailId.</item>
/// </list>
/// Views (boards, popups, castle) are in <see cref="SabukInfoService"/>.
/// </summary>
public sealed class SabukService(
    GuildWarBattlefieldService battlefields,
    GuildWarResultService results,
    SabukInfoService info,
    GuildService guilds,
    DominionService dominions,
    BuffRegistry buffs,
    ILogger<SabukService> log) : IGuildWar
{
    public const int SiteId = 1;

    private const int CastleRound = SabukObjectives.CastleRound;
    private const int CampCount = SabukObjectives.CampCount;

    public GuildWarKind Kind => GuildWarKind.Sabuk;

    private GameTables Data => guilds.Data;

    private SabukObjectives Objectives => new(battlefields, info, dominions, Data);

    private int SettingInt(string column) => info.Row?.Int(column) ?? 0;

    // ================================================================ rounds

    /// <summary>Open the fields of a round (Ready); R2 / R3 admit the previous round's holders.</summary>
    public async Task<List<GuildWarBattle>> OpenAsync(GuildWarSegment segment)
    {
        var previousRound = await results.RoundAsync(segment, segment.Round - 1);
        var previousHolders = previousRound.Where(result => result.WinnerGuildId > 0).ToList();
        var openEntry = segment.Round == 1 || (segment.Forced && previousHolders.Count == 0);

        var battles = new List<GuildWarBattle>();
        foreach (var roundRow in info.RoundRows(segment.Round))
        {
            var battle = battlefields.NewInstanceBattle(
                segment,
                roundRow.Int("StageId"),
                roundRow.Int("SabukRoundId"),
                openEntry: openEntry);
            battlefields.SetEntry(battle, 0, roundRow.Int("Common_EnterWarpLocationId"));

            if (segment.Round == CastleRound)
            {
                AssignCamps(battle, roundRow, previousHolders);
            }
            else
            {
                foreach (var holder in previousHolders)
                {
                    battle.Guilds.TryAdd(holder.WinnerGuildId, 0);
                }
            }

            battlefields.Registry.Add(battle);
            battles.Add(battle);
        }

        if (segment.Round > 1)
        {
            var selected = SelectedNtf(previousHolders.Select(holder => holder.WinnerGuildId));
            await battlefields.BroadcastAllAsync(PacketType.WorldClientNtfSabukSelectedGuildInfo, selected);
        }

        return battles;
    }

    /// <summary>R3 camps by the R2 stage each finalist holds (R3_NeedOwnStageId order), entry R3Camp0N_EnterWarpLocationId.</summary>
    private void AssignCamps(GuildWarBattle battle, CsvRow roundRow, List<GuildWarResult> finalists)
    {
        var campStages = GuildWarSpots.Ints(info.Row?["R3_NeedOwnStageId"] ?? "");

        foreach (var finalist in finalists)
        {
            var heldStage = info.RoundRow(finalist.Slot)?.Int("StageId") ?? 0;
            battle.Guilds[finalist.WinnerGuildId] = Math.Max(1, campStages.IndexOf(heldStage) + 1);
        }

        for (var camp = 1; camp <= CampCount; camp++)
        {
            battlefields.SetEntry(battle, camp, roundRow.Int($"R3Camp0{camp}_EnterWarpLocationId"));
        }
    }

    private static WORLD_CLIENT_NTF_SABUK_SELECTED_GUILD_INFO SelectedNtf(IEnumerable<long> guildIds)
    {
        var notice = new WORLD_CLIENT_NTF_SABUK_SELECTED_GUILD_INFO();
        var selected = guildIds
            .Distinct()
            .Select(id => new _sabuk_selected_guild_info { GuildUid = (ulong)id });
        notice.SabukSelectedGuildInfoList.AddRange(selected);

        return notice;
    }
    /// <summary>Fighting starts: the capture monster (R3: held by the castle owner when it fights), outposts.</summary>
    public async Task OnBattleStartAsync(GuildWarBattle battle)
    {
        if (info.RoundRow(battle.Slot) is not { } roundRow)
        {
            return;
        }

        await Objectives.SpawnAtStartAsync(battle, roundRow);
    }

    /// <summary>Buff monsters: BuffMonster_OpenTimeSec into the battle at GuardianLocation0N.</summary>
    public async Task TickAsync(GuildWarBattle battle, long now)
    {
        if (info.RoundRow(battle.Slot) is not { } roundRow)
        {
            return;
        }

        if (now - battle.BattleAt != roundRow.Long("BuffMonster_OpenTimeSec"))
        {
            return;
        }

        await Objectives.SpawnGuardiansAsync(battle, roundRow);
    }

    // ================================================================ kills

    public async Task OnObjectiveKilledAsync(
        GuildWarBattle battle,
        GuildWarObjective objective,
        MonsterEntity monster,
        PlayerEntity killer,
        long guildId)
    {
        if (guildId == 0)
        {
            return;
        }

        battle.Guilds.TryAdd(guildId, 0);
        var user = battle.User(killer.CharacterId, killer.Name, guildId, killer.ClassId);
        var now = UnixTime.Now;

        switch (objective.Role)
        {
            case GuildWarObjectiveRole.Capture:
                user.Add(0, GuildWarRules.CaptureScore, 0, now);
                await CaptureAsync(battle, objective, killer, guildId);
                break;

            case GuildWarObjectiveRole.Outpost:
                user.Add(0, 0, 1, now);
                await TakeOutpostAsync(battle, objective, guildId);
                break;

            case GuildWarObjectiveRole.Guardian:
                user.Add(0, 0, 1, now);
                await BuffGuildAsync(battle, objective, guildId);
                break;

            default:
                user.Add(0, 0, 1, now);
                break;
        }
    }

    private async Task CaptureAsync(GuildWarBattle battle, GuildWarObjective capture, PlayerEntity killer, long guildId)
    {
        var now = UnixTime.Now;

        battle.HolderGuildId = guildId;
        battle.HolderSince = now;
        battle.AddScore(guildId, GuildWarRules.CaptureScore);
        await battlefields.RespawnObjectiveAsync(battle, capture, guildId);

        var notice = new GAME_CLIENT_NTF_SABUK_CAPTURE_MONSTER_INFO
        {
            CaptureMonsterInfo = new _sabuk_capture_monster_info
            {
                MonsterTid = capture.MonsterId,
                OccupyGuildUid = (ulong)guildId,
            },
            MvpUserName = killer.Name,
            CaptureOccupyBanishTime = (ulong)(now + SettingInt("CaptureBanishTimeSec")),
        };
        await battle.Zone.SendAllAsync(PacketType.GameClientNtfSabukCaptureMonsterInfo, notice);

        log.LogInformation("sabuk: field {Tid} captured by guild {Guild} ({Name})", battle.Slot, guildId, killer.Name);
    }

    private static async Task TakeOutpostAsync(GuildWarBattle battle, GuildWarObjective outpost, long guildId)
    {
        outpost.OwnerGuildId = guildId;
        outpost.RespawnAt = UnixTime.Now + Math.Max(1, outpost.RespawnSeconds);

        var notice = new GAME_CLIENT_NTF_SABUK_OUTPOST_MONSTER_INFO
        {
            OutpostMonsterInfo = new _sabuk_outpost_monster_info
            {
                MonsterTid = outpost.MonsterId,
                OccupyGuildUid = (ulong)guildId,
            },
        };
        await battle.Zone.SendAllAsync(PacketType.GameClientNtfSabukOutpostMonsterInfo, notice);
    }

    private async Task BuffGuildAsync(GuildWarBattle battle, GuildWarObjective guardian, long guildId)
    {
        guardian.RespawnAt = UnixTime.Now + Math.Max(1, guardian.RespawnSeconds);
        await SabukObjectives.SendGuardianInfoAsync(battle, guardian, guardian.RespawnAt);

        var buffId = Data.Table("GUILD_WAR_MONSTER").Find("MonsterId", guardian.MonsterId)?.Int("BuffMonster_RewardBuffId") ?? 0;
        if (buffId <= 0)
        {
            return;
        }

        var guildPlayers = battle.Zone.Players.Values
            .Where(player => battle.Users.TryGetValue(player.CharacterId, out var user) && user.GuildId == guildId)
            .ToList();

        foreach (var player in guildPlayers)
        {
            await buffs.AttachAsync(BuffRegistry.Player(player.CharacterId), buffId, 1, zoneUid: battle.Zone.Uid, roll: false);
        }
    }

    /// <summary>PvP kill: GUILD_WAR_SABUK.PointsPerPlayerKill.</summary>
    public Task OnPlayerKillAsync(GuildWarBattle battle, PlayerEntity killer, long killerGuild, long victimGuild)
    {
        var points = (uint)Math.Max(1, SettingInt("PointsPerPlayerKill"));
        var user = battle.User(killer.CharacterId, killer.Name, killerGuild, killer.ClassId);
        user.Add(points, 0, 0, UnixTime.Now);

        return Task.CompletedTask;
    }

    // ================================================================ results

    /// <summary>A field's time is up: the capture holder wins it; R3's winner takes the castle.</summary>
    public async Task SettleAsync(GuildWarBattle battle)
    {
        var winner = battle.HolderGuildId;
        battle.WinnerGuildId = winner;

        var loser = battle.Users.Values
            .Select(user => user.GuildId)
            .FirstOrDefault(guildId => guildId != winner && guildId != 0);
        if (!await results.SaveAsync(battle, winner, loser))
        {
            return;
        }

        await RewardAsync(battle, winner);

        if (battle.Round == CastleRound && winner > 0)
        {
            await results.ChangeOwnerAsync(
                SettingInt("R3_WinRewardDominionId"),
                winner,
                SettingInt("R3_DominionGetMailId"),
                SettingInt("R3_DominionReturnMailId"));
        }

        await SendResultAsync(battle, winner);

        log.LogInformation("sabuk r{Round} field {Tid}: won by guild {Guild}", battle.Round, battle.Slot, winner);
    }

    private async Task SendResultAsync(GuildWarBattle battle, long winner)
    {
        var mvp = battle.Mvp();
        var result = new GAME_CLIENT_NTF_RESULT_SABUK_TO_BATTLE_USER
        {
            OccupyGuildInfo = GuildWarViews.SabukGuild(await guilds.FindAsync(winner)),
            MvpUserUid = (ulong)(mvp?.CharacterId ?? 0),
            MvpUserName = mvp?.Name ?? "",
        };
        result.UserRankingInfoList.AddRange(GuildWarViews.SabukRanking(battle));

        await battle.Zone.SendAllAsync(PacketType.GameClientNtfResultSabukToBattleUser, result);
    }

    private async Task RewardAsync(GuildWarBattle battle, long winner)
    {
        var prefix = $"R{battle.Round}_";

        foreach (var user in battle.Users.Values)
        {
            var won = user.GuildId == winner && winner != 0;
            var rewardId = SettingInt(prefix + (won ? "WinRewardId" : "LoseRewardId"));

            if (RewardRow(rewardId) is { } reward)
            {
                await results.MailRewardRowAsync(user.CharacterId, reward);
            }
        }

        if (battle.Mvp() is { } mvp && RewardRow(SettingInt(prefix + "MVPRewardId")) is { } mvpReward)
        {
            await results.MailRewardRowAsync(mvp.CharacterId, mvpReward);
        }

        var guildMoneyId = SettingInt(prefix + "WinRewardGuildMoneyId01");
        var guildMoneyCount = info.Row?.Long(prefix + "WinRewardGuildMoneyCnt01") ?? 0;
        await results.AddGuildMoneyAsync(winner, guildMoneyId, guildMoneyCount);
    }

    private CsvRow? RewardRow(int rewardId) =>
        rewardId <= 0 ? null : Data.Table("GUILD_WAR_SABUK_REWARD").Find("RewardId", rewardId);

    // ================================================================ views

    public Task SendZoneEnterInfoAsync(GuildWarBattle battle, PlayerEntity player, long guildId) =>
        info.SendZoneEnterInfoAsync(battle, player);

    public Task BroadcastStatusAsync(GuildWarSegment segment)
    {
        var notice = new WORLD_CLIENT_NTF_SABUK_INFO { SabukInfo = info.SabukInfo() };

        return battlefields.BroadcastAllAsync(PacketType.WorldClientNtfSabukInfo, notice);
    }
}
