using Microsoft.Extensions.Logging;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Dominions;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Game.Guilds;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.StrongPoints;

/// <summary>
/// Strong points (GUILD_WAR_STRONG_POINT), fought on the field stage of each world during the unprotected window (status 3;
/// 2 protected otherwise, straight after the window too): the win target (WinTargetId, the Monolith) stands at the stage's
/// MONOLITH map marker; killing it makes the killer's guild its holder and it comes back with WinTargetHPRecoveryRate
/// (1/10000) of its HP. The holder at the end occupies the strong point and Reward_DominionId (dominions are not per world:
/// the default world's fight decides ownership), gets Reward_Money* and the reward mails.
/// </summary>
public sealed class StrongPointWarService(
    GuildWarBattlefieldService battlefields,
    GuildWarResultService results,
    GuildService guilds,
    DominionService dominions,
    ILogger<StrongPointWarService> log) : IGuildWar
{
    /// <summary>The win target's HP is pushed every this many seconds.</summary>
    private const int HpPushSeconds = 5;

    /// <summary>WinTargetHPRecoveryRate is out of this many.</summary>
    private const int RecoveryRateScale = 10000;

    /// <summary>How many schedule phases ahead to look for the next visible status change.</summary>
    private const int MaxPhasesToSkip = 4;

    public GuildWarKind Kind => GuildWarKind.StrongPoint;

    public CsvRow? Row(int strongPointTid) =>
        guilds.Data.Table("GUILD_WAR_STRONG_POINT").Find("StrongPointId", strongPointTid);

    public async Task<_strong_point_info_v2> InfoAsync(int strongPointTid)
    {
        var registry = battlefields.Registry;
        var site = new GuildWarSite(Kind, strongPointTid);
        var segment = registry.Current(site);
        var status = GuildWarStatus.Of(segment);

        // The next change of the shown status (3 before a window, 2 after it): phases that show the same status, such as
        // the eviction time, are skipped.
        var nextChange = segment.End;
        var nextStatus = status;

        for (var phase = 0; phase < MaxPhasesToSkip && nextChange != long.MaxValue && nextStatus == status; phase++)
        {
            var upcoming = registry.Current(site, nextChange);
            nextStatus = GuildWarStatus.Of(upcoming);

            if (nextStatus == status)
            {
                nextChange = upcoming.End;
            }
        }

        return new _strong_point_info_v2
        {
            StrongPointTid = strongPointTid,
            StrongPointStatus = (uint)status,
            NextStrongPointStatus = (uint)nextStatus,
            NextStatusTime = nextChange == long.MaxValue ? 0 : nextChange,
            OccupationGuildInfo = await dominions.OwnerSimpleAsync(strongPointTid),
            OccupyTime = await dominions.OccupyTimeAsync(strongPointTid),
        };
    }

    public Task<List<GuildWarBattle>> OpenAsync(GuildWarSegment segment)
    {
        var row = Row(segment.SiteId);
        List<GuildWarBattle> battles = row is null ? [] : battlefields.OpenFieldBattles(segment, row.Int("StageId"));

        return Task.FromResult(battles);
    }

    public async Task OnBattleStartAsync(GuildWarBattle battle)
    {
        var row = Row(battle.SiteId);
        if (row is null)
        {
            return;
        }

        var location = WinTargetLocation(battle, row);
        if (location is null)
        {
            return;
        }

        var owner = (await dominions.FindAsync(battle.SiteId))?.OwnerGuildId ?? 0;
        battle.HolderGuildId = owner;
        battle.HolderSince = UnixTime.Now;

        var winTargetId = row.Int("WinTargetId");
        var winTarget = new GuildWarObjective
        {
            Role = GuildWarObjectiveRole.WinTarget,
            MonsterId = winTargetId,
            Spawn = GuildWarSpots.Point(battle.StageId, winTargetId, location),
        };

        await battlefields.AddObjectiveAsync(battle, winTarget, owner);
    }

    /// <summary>
    /// Every 5 s: the win target's HP to the field (GAME_CLIENT_NTF_STRONG_POINT_WIN_TARGET_HP_INFO).
    /// </summary>
    public async Task TickAsync(GuildWarBattle battle, long now)
    {
        if (now % HpPushSeconds != 0)
        {
            return;
        }

        var winTarget = WinTargetOf(battle);
        if (winTarget is null || winTarget.MonsterUid == 0)
        {
            return;
        }

        var monster = battle.Zone.Monsters.GetValueOrDefault(winTarget.MonsterUid);
        if (monster is null)
        {
            return;
        }

        var notice = new GAME_CLIENT_NTF_STRONG_POINT_WIN_TARGET_HP_INFO
        {
            StrongPointWinTargetHpInfo = new _strong_point_win_target_hp_info
            {
                MonsterUid = monster.Uid,
                CurHp = (uint)Math.Max(0, monster.Hp),
            },
        };

        await battle.Zone.SendAllAsync(PacketType.GameClientNtfStrongPointWinTargetHpInfo, notice);
    }

    public async Task OnObjectiveKilledAsync(
        GuildWarBattle battle,
        GuildWarObjective objective,
        MonsterEntity monster,
        PlayerEntity killer,
        long guildId)
    {
        var now = UnixTime.Now;
        var user = battle.User(killer.CharacterId, killer.Name, guildId, killer.ClassId);
        user.Add(0, GuildWarRules.CaptureScore, 0, now);

        if (objective.Role != GuildWarObjectiveRole.WinTarget || guildId == 0)
        {
            return;
        }

        battle.HolderGuildId = guildId;
        battle.HolderSince = now;

        var recoveryRate = Row(battle.SiteId)?.Int("WinTargetHPRecoveryRate") ?? RecoveryRateScale;
        var clampedRate = Math.Clamp(recoveryRate, 1, RecoveryRateScale);
        var respawnHp = (int)Math.Max(1, (long)monster.MaxHp * clampedRate / RecoveryRateScale);

        await battlefields.RespawnObjectiveAsync(battle, objective, guildId, respawnHp);

        var notice = new GAME_CLIENT_NTF_STRONG_POINT_WIN_TARGET_INFO
        {
            StrongPointWinTargetInfo = new _strong_point_win_target_info
            {
                MonsterUid = objective.MonsterUid,
                CurHp = (uint)(battle.Zone.Monsters.GetValueOrDefault(objective.MonsterUid)?.Hp ?? 0),
                OccupyGuildInfo = GuildService.Simple(await guilds.FindAsync(guildId)),
            },
        };

        await battle.Zone.SendAllAsync(PacketType.GameClientNtfStrongPointWinTargetInfo, notice);
    }

    public async Task SettleAsync(GuildWarBattle battle)
    {
        var row = Row(battle.SiteId);
        if (row is null)
        {
            return;
        }

        var winner = battle.HolderGuildId;
        battle.WinnerGuildId = winner;

        if (!await results.SaveAsync(battle, winner, 0))
        {
            return;
        }

        if (winner > 0 && battle.WorldId == battlefields.DefaultWorldId)
        {
            await ChangeOwnersAsync(battle, row, winner);
        }

        if (winner > 0)
        {
            await RewardAsync(battle, row, winner);
        }

        var winnerGuild = await guilds.FindAsync(winner);

        var battleResult = new GAME_CLIENT_NTF_RESULT_STRONG_POINT_TO_BATTLE_USER
        {
            OccupationGuildSimpleInfo = GuildService.Simple(winnerGuild),
            MvpUserName = battle.Mvp(winner)?.Name ?? "",
            ReturnStrongPointTid = battle.SiteId,
        };

        var worldResult = new WORLD_CLIENT_NTF_RESULT_STRONG_POINT_TO_ALL_USER
        {
            StrongPointTid = battle.SiteId,
            OccupationGuildName = winnerGuild?.Name ?? "",
        };

        await battle.Zone.SendAllAsync(PacketType.GameClientNtfResultStrongPointToBattleUser, battleResult);
        await guilds.World.SendAllAsync(
            PacketType.WorldClientNtfResultStrongPointToAllUser,
            worldResult,
            battle.WorldId);

        log.LogInformation(
            "strong point {Tid} (world {World}): held by guild {Guild}",
            battle.SiteId,
            battle.WorldId,
            winner);
    }

    public async Task SendZoneEnterInfoAsync(GuildWarBattle battle, PlayerEntity player, long guildId)
    {
        var winTarget = WinTargetOf(battle);
        var winTargetHp = winTarget is null ? 0 : battle.Zone.Monsters.GetValueOrDefault(winTarget.MonsterUid)?.Hp ?? 0;
        var dominion = await dominions.FindAsync(battle.SiteId);

        var notice = new GAME_CLIENT_NTF_STRONG_POINT_ZONE_ENTER_INFO
        {
            StrongPointInfo = await InfoAsync(battle.SiteId),
            StrongPointWinTargetInfo = new _strong_point_win_target_info
            {
                MonsterUid = winTarget?.MonsterUid ?? 0,
                CurHp = (uint)winTargetHp,
                OccupyGuildInfo = GuildService.Simple(await guilds.FindAsync(battle.HolderGuildId)),
            },
            WinTargetOccupyTime = battle.HolderSince,
            GameEndTime = battle.EndsAt,
            OccupyGuildProclamation = dominion?.Proclamation ?? "",
        };

        await player.SendToAsync(PacketType.GameClientNtfStrongPointZoneEnterInfo, notice);
    }

    public Task BroadcastStatusAsync(GuildWarSegment segment)
    {
        var notice = new WORLD_CLIENT_NTF_STRONG_POINT_STATUS
        {
            StrongPointTid = segment.SiteId,
            StrongPointStatus = GuildWarStatus.Of(segment),
        };

        return guilds.World.SendAllAsync(PacketType.WorldClientNtfStrongPointStatus, notice);
    }

    private static GuildWarObjective? WinTargetOf(GuildWarBattle battle)
    {
        return battle.Objectives.FirstOrDefault(objective => objective.Role == GuildWarObjectiveRole.WinTarget);
    }

    /// <summary>The stage's Monolith marker, else the occupation warp location or the stage start.</summary>
    private float[]? WinTargetLocation(GuildWarBattle battle, CsvRow row)
    {
        var marker = GuildWarSpots.Marker(guilds.Data, battle.StageId, WaypointSubType.Monolith);
        if (marker is not null)
        {
            return marker;
        }

        var warps = battlefields.Warps;
        var fallback = warps.Location(row.Int("OccupationGuildWarpLocationId")) ?? warps.StartOf(battle.StageId);

        return GuildWarSpots.Of(fallback);
    }

    private async Task ChangeOwnersAsync(GuildWarBattle battle, CsvRow row, long winner)
    {
        await results.ChangeOwnerAsync(
            battle.SiteId,
            winner,
            row.Int("MailPresetId_Dominion_Change"),
            row.Int("MailPresetId_Dominion_Return"));

        var rewardDominion = row.Int("Reward_DominionId");
        if (rewardDominion > 0 && rewardDominion != battle.SiteId)
        {
            await results.ChangeOwnerAsync(rewardDominion, winner, 0, 0);
        }
    }

    private async Task RewardAsync(GuildWarBattle battle, CsvRow row, long winner)
    {
        await results.AddGuildMoneyAsync(winner, row.Int("Reward_MoneyId"), row.Long("Reward_MoneyValue"));

        var winningUsers = battle.Users.Values.Where(user => user.GuildId == winner);
        foreach (var user in winningUsers)
        {
            await results.Mail.SendPresetAsync(user.CharacterId, row.Int("MailPresetId_RewardCharacter"));
        }

        var winnerGuild = await guilds.FindAsync(winner);
        if (winnerGuild is not null)
        {
            await results.Mail.SendPresetAsync(winnerGuild.MasterId, row.Int("MailPresetId_RewardGuild"));
        }
    }
}
