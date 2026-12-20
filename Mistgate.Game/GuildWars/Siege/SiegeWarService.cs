using Microsoft.Extensions.Logging;
using Mistgate.Config;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Game.Guilds;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Siege;

/// <summary>
/// Castle siege. The defender owns the castle's dominion, the attacker is the auction's top bidder (the other bids are refunded
/// when the auction closes; without an attacker the siege is cancelled). The attacker wins by destroying the capture point,
/// the defender by holding until the run time ends. The winner owns the dominion and gets the guild rewards; fighters get
/// personal rewards by camp and points, the MVP an extra one.
/// </summary>
public sealed class SiegeWarService(
    GuildWarService wars,
    GuildWarBattlefieldService battlefields,
    GuildWarResultService results,
    SiegeInfoService info,
    GuildWarPurchaseService purchases,
    GuildService guilds,
    ServerConfig config,
    ILogger<SiegeWarService> log) : IGuildWar
{
    private const int LeverCount = 4;

    private readonly SiegeRewards siegeRewards = new(results, guilds);

    private readonly SiegeRankingService ranking = new(guilds);

    public GuildWarKind Kind => GuildWarKind.Siege;

    public async Task OnPhaseAsync(GuildWarSegment segment)
    {
        if (segment.Phase == GuildWarPhase.Application)
        {
            // Bids left over from an earlier auction.
            await info.RefundAsync(segment.SiteId, keepTop: false);
        }

        if (segment.Phase is GuildWarPhase.Matched or GuildWarPhase.Closed)
        {
            await info.RefundAsync(segment.SiteId, keepTop: true);
            await guilds.World.SendAllAsync(
                PacketType.WorldClientNtfSiegeAuctionCandidateStatus,
                new WORLD_CLIENT_NTF_SIEGE_AUCTION_CANDIDATE_STATUS());
            await CancelWithoutAttackerAsync(segment);
        }
    }

    public async Task<List<GuildWarBattle>> OpenAsync(GuildWarSegment segment)
    {
        if (info.Siege(segment.SiteId) is not { } siege || await CancelWithoutAttackerAsync(segment))
        {
            return [];
        }

        var defender = await info.DefenderAsync(segment.SiteId);
        var attacker = await info.AttackerAsync(segment.SiteId);

        var battle = battlefields.NewInstanceBattle(segment, siege.Int("Siege_StageId"), 0, openEntry: false);
        if (defender > 0)
        {
            battle.Guilds[defender] = GuildWarRules.CampDefense;
        }

        battle.Guilds[attacker] = GuildWarRules.CampOffense;
        battlefields.SetEntry(battle, GuildWarRules.CampDefense, siege.Int("EnterWarpLocationId_Defense"));
        battlefields.SetEntry(battle, GuildWarRules.CampOffense, siege.Int("EnterWarpLocationId_Offense"));
        battlefields.Registry.Add(battle);

        return [battle];
    }

    /// <summary>Spawns the castle gate, the gate levers and the capture point.</summary>
    public async Task OnBattleStartAsync(GuildWarBattle battle)
    {
        if (info.Siege(battle.SiteId) is not { } siege)
        {
            return;
        }

        var defender = Defender(battle);

        var gate = GuildWarSpots.Xyz(siege["CastleGate_DieIconLocation"]);
        if (!GuildWarSpots.IsZero(gate))
        {
            await AddObjectiveAsync(battle, GuildWarObjectiveRole.Gate, siege.Int("CastleGateId"), gate, defender);
        }

        for (var lever = 1; lever <= LeverCount; lever++)
        {
            var leverId = siege.Int($"GateLeverId0{lever}");
            var spot = GuildWarSpots.Xyz(siege[$"GateLeverId0{lever}_DieIconLocation"]);

            if (leverId > 0 && !GuildWarSpots.IsZero(spot))
            {
                await AddObjectiveAsync(battle, GuildWarObjectiveRole.Lever, leverId, spot, defender, lever);
            }
        }

        // The game data has no spot for the capture point, so it is an operator setting.
        var capture = GuildWarSpots.Xyz(config.SiegeCaptureLocation);
        if (GuildWarSpots.IsZero(capture))
        {
            capture = GuildWarSpots.Xyz(siege["ReadyZoneLocation_Defense"]);
        }

        await AddObjectiveAsync(battle, GuildWarObjectiveRole.Capture, siege.Int("CaptureId_SiegeWin"), capture, defender);
    }

    public async Task OnObjectiveKilledAsync(
        GuildWarBattle battle,
        GuildWarObjective objective,
        MonsterEntity monster,
        PlayerEntity killer,
        long guildId)
    {
        var user = battle.User(killer.CharacterId, killer.Name, guildId, killer.ClassId);

        if (objective.Role != GuildWarObjectiveRole.Capture)
        {
            user.Add(0, 0, 1, UnixTime.Now);
            await SendPointAsync(battle, user, killer, objective, guildId);
            return;
        }

        user.Add(0, GuildWarRules.CaptureScore, 0, UnixTime.Now);
        await SendPointAsync(battle, user, killer, objective, guildId);

        if (battle.CampOf(guildId) != GuildWarRules.CampOffense)
        {
            await battlefields.RespawnObjectiveAsync(battle, objective, objective.OwnerGuildId);
            return;
        }

        // The castle has fallen.
        battle.HolderGuildId = guildId;
        await wars.EndBattleAsync(battle, guildId);
    }

    /// <summary>The attackers buy a siege tower or catapult (commanders of the offense camp only).</summary>
    public async Task<(PacketError Error, int Remain)> BuyWeaponAsync(long characterId, int monsterTid)
    {
        var battle = battlefields.Registry.BattleOf(characterId);
        if (battle is not { Kind: GuildWarKind.Siege } || !battle.Zone.Players.ContainsKey(characterId))
        {
            return (PacketError.SiegeErrorNotSiegeBattleField, 0);
        }

        if (!battle.Fighting)
        {
            return (PacketError.SiegeFailByInvalidReqInStatus, 0);
        }

        if (await guilds.MineAsync(characterId) is not (var guild, var member))
        {
            return (PacketError.SiegeErrorNotGuildMember, 0);
        }

        if (battle.CampOf(guild.Id) != GuildWarRules.CampOffense)
        {
            return (PacketError.SiegeFailByInvalidReqInCampKind, 0);
        }

        if (!guilds.Can(member, "Can_War") && member.Grade > GuildService.GradeVice)
        {
            return (PacketError.GuildNotAuthority, 0);
        }

        var slot = info.Siege(battle.SiteId) is { } siege ? SiegeWeapons.Slot(siege, monsterTid) : null;
        var purchase = await purchases.BuyAsync(battle, guild.Id, monsterTid, GuildWarRules.CampOffense, slot);

        if (purchase.Error == GuildWarPurchaseError.None)
        {
            var notice = new GAME_CLIENT_NTF_SIEGE_WEAPON_BUY
            {
                BuyerUserName = guilds.World.Find(characterId)?.Name ?? "",
                BuyMonsterTid = monsterTid,
            };

            await battle.Zone.SendAllAsync(PacketType.GameClientNtfSiegeWeaponBuy, notice);
        }

        return (SiegeWeapons.ToPacketError(purchase.Error), purchase.RemainSeconds);
    }

    public async Task SettleAsync(GuildWarBattle battle)
    {
        if (info.Siege(battle.SiteId) is not { } siege)
        {
            return;
        }

        var defender = Defender(battle);
        var attacker = Attacker(battle);

        if (battle.WinnerGuildId <= 0)
        {
            // The capture point held to the end.
            battle.WinnerGuildId = defender;
        }

        var winner = battle.WinnerGuildId;
        var loser = winner == attacker ? defender : attacker;
        if (!await results.SaveAsync(battle, winner, loser, offenseBid: await info.TopBidAsync(battle.SiteId)))
        {
            return;
        }

        if (winner == attacker && attacker > 0)
        {
            await results.ChangeOwnerAsync(
                info.DominionOf(battle.SiteId),
                attacker,
                siege.Int("MailPresetId_Dominion_Change"),
                siege.Int("MailPresetId_Dominion_Return"));
        }

        await results.AddGuildMoneyAsync(winner, siege.Int("Reward_GuildMoneyId01"), siege.Long("Reward_GuildMoneyCnt01"));
        await siegeRewards.MailGuildRewardAsync(winner, siege.Int("MailPresetId_RewardGuild"));
        await siegeRewards.MailPersonalRewardsAsync(battle, winner);
        await info.ClearBidsAsync(battle.SiteId);
        await AnnounceResultAsync(battle, winner == attacker);
    }

    public async Task SendZoneEnterInfoAsync(GuildWarBattle battle, PlayerEntity player, long guildId)
    {
        var user = battle.Users.GetValueOrDefault(player.CharacterId);
        var now = UnixTime.Now;

        var notice = new GAME_CLIENT_NTF_SIEGE_ZONE_ENTER_INFO
        {
            SiegeInfo = await info.SiegeInfoAsync(battle.SiteId),
            GuildCampKind = battle.CampOf(guildId),
            SiegeBattleGuildsSimpleInfo = new _siege_battle_guilds_simple_info
            {
                DefenseMainGuildSimpleInfo = GuildService.Simple(await guilds.FindAsync(Defender(battle))),
                OffenseMainGuildSimpleInfo = GuildService.Simple(await guilds.FindAsync(Attacker(battle))),
            },
            SiegeUserPointInfo = new _siege_user_point_info
            {
                PlayerKillScore = user?.PlayerKill ?? 0,
                OccupationScore = user?.Occupation ?? 0,
                MonsterKillScore = user?.MonsterKill ?? 0,
            },
            SiegeRunTimeMinute = info.Siege(battle.SiteId)?.Int("SiegeRunTimeMinute") ?? 0,
        };

        var weapons = battle.Objectives
            .Where(objective => objective.Role == GuildWarObjectiveRole.Weapon)
            .Select(weapon => new _siege_weapon_info
            {
                MonsterTid = weapon.MonsterId,
                ProductionRemainSecond = (int)Math.Max(0, weapon.RespawnAt - now),
            });

        notice.SiegeWeaponInfoList.AddRange(weapons);

        await player.SendToAsync(PacketType.GameClientNtfSiegeZoneEnterInfo, notice);
    }

    public async Task BroadcastStatusAsync(GuildWarSegment segment)
    {
        var status = new WORLD_CLIENT_NTF_SIEGE_BATTLE_STATUS
        {
            SiegeTid = segment.SiteId,
            SiegeBattleStatus = info.StatusOf(battlefields.Registry.Current(Kind, segment.SiteId)),
        };

        await guilds.World.SendAllAsync(PacketType.WorldClientNtfSiegeBattleStatus, status);

        if (segment.Phase == GuildWarPhase.Battle)
        {
            await guilds.World.SendAllAsync(
                PacketType.WorldClientNtfStartSiegeBattle,
                new WORLD_CLIENT_NTF_START_SIEGE_BATTLE { SiegeTid = segment.SiteId });
        }
    }

    private static long Defender(GuildWarBattle battle) =>
        battle.Guilds.FirstOrDefault(entry => entry.Value == GuildWarRules.CampDefense).Key;

    private static long Attacker(GuildWarBattle battle) =>
        battle.Guilds.FirstOrDefault(entry => entry.Value == GuildWarRules.CampOffense).Key;

    /// <summary>The auction closed without a valid bid: the cycle is called off. True = cancelled.</summary>
    private async Task<bool> CancelWithoutAttackerAsync(GuildWarSegment segment)
    {
        var attacker = await info.AttackerAsync(segment.SiteId);
        if (attacker != 0 && attacker != await info.DefenderAsync(segment.SiteId))
        {
            return false;
        }

        if (battlefields.Registry.Current(segment.Kind, segment.SiteId).Cancelled)
        {
            return true;
        }

        log.LogInformation("siege {Siege}: no attacker, cancelled", segment.SiteId);
        battlefields.Registry.Cancel(segment);

        var notice = new WORLD_CLIENT_NTF_CANCEL_SIEGE_TO_ALL_USER { SiegeInfo = await info.SiegeInfoAsync(segment.SiteId) };
        await guilds.World.SendAllAsync(PacketType.WorldClientNtfCancelSiegeToAllUser, notice);

        return true;
    }

    private Task<GuildWarObjective?> AddObjectiveAsync(
        GuildWarBattle battle,
        GuildWarObjectiveRole role,
        int monsterId,
        float[] spot,
        long owner,
        int tid = 0)
    {
        var objective = new GuildWarObjective
        {
            Role = role,
            MonsterId = monsterId,
            Camp = GuildWarRules.CampDefense,
            Tid = tid,
            Spawn = GuildWarSpots.Point(battle.StageId, monsterId, spot[0], spot[1], spot[2]),
        };

        return battlefields.AddObjectiveAsync(battle, objective, owner);
    }

    private static Task SendPointAsync(
        GuildWarBattle battle,
        GuildWarUserScore user,
        PlayerEntity killer,
        GuildWarObjective objective,
        long guildId)
    {
        var notice = new GAME_CLIENT_NTF_SIEGE_POINT_INFO
        {
            SiegeUserPointInfo = new _siege_user_point_info
            {
                PlayerKillScore = user.PlayerKill,
                OccupationScore = user.Occupation,
                MonsterKillScore = user.MonsterKill,
            },
            PointAcquireType = (int)objective.Role,
            AcquireGuildCampKind = battle.CampOf(guildId),
            AcquireUserUid = (ulong)killer.CharacterId,
            AttackerPlayerName = killer.Name,
            TargetMonsterTid = objective.MonsterId,
            AcquireGuildUid = (ulong)guildId,
        };

        return killer.SendToAsync(PacketType.GameClientNtfSiegePointInfo, notice);
    }

    private async Task AnnounceResultAsync(GuildWarBattle battle, bool offenseWon)
    {
        var result = new GAME_CLIENT_NTF_RESULT_SIEGE_TO_BATTLE_USER
        {
            WinType = offenseWon ? GuildWarRules.CampOffense : GuildWarRules.CampDefense,
            OccupationGuildSimpleInfo = GuildService.Simple(await guilds.FindAsync(battle.WinnerGuildId)),
            MvpUserName = battle.Mvp()?.Name ?? "",
        };

        result.RankInfoList.AddRange(await ranking.RankAsync(battle));
        await battle.Zone.SendAllAsync(PacketType.GameClientNtfResultSiegeToBattleUser, result);

        var notice = new WORLD_CLIENT_NTF_RESULT_SIEGE_TO_ALL_USER { SiegeInfo = await info.SiegeInfoAsync(battle.SiteId) };
        await guilds.World.SendAllAsync(PacketType.WorldClientNtfResultSiegeToAllUser, notice);
    }
}
