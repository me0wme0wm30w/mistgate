using Microsoft.Extensions.Logging;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.Dominions;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Game.Guilds;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Plunder;

/// <summary>
/// Plunder (GUILD_WAR_PLUNDER): defender = owner of Defender_DominionId (no owner = nothing to plunder), attackers = guilds ranked
/// within ReqOffenseGuildRanking. Battle on stage StageId: the boss (Bossid) at the stage's war-boss map marker; the defenders may
/// buy traps (Trapid0N). An attacker killing the boss ends the plunder and takes up to GUILD_WAR_PLUNDER_REWARD.TaxMoneyMaxCnt
/// darksteel from the defender's dominion storage into its guild funds; else the defense holds. Status (_plunder_info.plunder_status):
/// 1 ready, 2 battle, then straight back to 0 (the result goes to the fighters only); a change of the defending dominion's owner
/// during the heist ends it (status 3, "the King clan has changed").
/// </summary>
public sealed class PlunderWarService(
    GuildWarService wars,
    GuildWarBattlefieldService battlefields,
    GuildWarResultService results,
    GuildWarPurchaseService purchases,
    GuildService guilds,
    DominionService dominions,
    ILogger<PlunderWarService> log) : IGuildWar
{
    private const int OwnerCheckIntervalSeconds = 5;
    private const int TrapSlotCount = 2;

    public GuildWarKind Kind => GuildWarKind.Plunder;

    public int JoinCamp => GuildWarRules.CampOffense;

    public CsvRow? Row(int plunderTid) => guilds.Data.Table("GUILD_WAR_PLUNDER").Find("PlunderId", plunderTid);

    public async Task<_plunder_info> InfoAsync(int plunderTid)
    {
        var row = Row(plunderTid);
        var occupier = row is null
            ? new _guild_simple_info()
            : await dominions.OwnerSimpleAsync(row.Int("Defender_DominionId"));

        return new _plunder_info
        {
            PlunderTid = plunderTid,
            PlunderStatus = battlefields.Registry.StatusOf(Kind, plunderTid),
            OccupyGuildInfo = occupier,
            PlunderBattleStartTime = (ulong)battlefields.Registry.BattleStartOf(Kind, plunderTid),
        };
    }

    /// <summary>Darksteel taken from the defender this plunder (black_iron_plunder_total_count).</summary>
    public static long PlunderedOf(GuildWarBattle battle) =>
        battle.GuildScore
            .Where(score => battle.CampOf(score.Key) != GuildWarRules.CampDefense)
            .Sum(score => score.Value);

    public async Task<List<GuildWarBattle>> OpenAsync(GuildWarSegment segment)
    {
        if (Row(segment.SiteId) is not { } row)
        {
            return [];
        }

        var defender = await DominionOwnerAsync(row);
        if (defender == 0)
        {
            log.LogInformation("plunder {Id}: no defender, nothing to plunder", segment.SiteId);
            return [];
        }

        var battle = battlefields.NewInstanceBattle(segment, row.Int("StageId"), 0, openEntry: true);
        battle.Guilds[defender] = GuildWarRules.CampDefense;
        battlefields.SetEntry(battle, GuildWarRules.CampDefense, row.Int("EnterWarpLocationId_Defense"));
        battlefields.SetEntry(battle, GuildWarRules.CampOffense, row.Int("EnterWarpLocationId_Offense"));

        battlefields.Registry.Add(battle);

        return [battle];
    }

    private async Task<long> DominionOwnerAsync(CsvRow row)
    {
        var dominion = await dominions.FindAsync(row.Int("Defender_DominionId"));

        return dominion?.OwnerGuildId ?? 0;
    }

    private static long DefenderOf(GuildWarBattle battle) =>
        battle.Guilds.FirstOrDefault(entry => entry.Value == GuildWarRules.CampDefense).Key;

    /// <summary>Attackers must be ranked within ReqOffenseGuildRanking.</summary>
    public async Task<PacketError> CanJoinAsync(GuildWarBattle battle, Guild guild)
    {
        var requiredRank = Row(battle.SiteId)?.Int("ReqOffenseGuildRanking") ?? 0;
        if (requiredRank <= 0)
        {
            return PacketError.None;
        }

        var rank = await guilds.RankAsync(guild);

        return rank > 0 && rank <= requiredRank ? PacketError.None : PacketError.PlunderZoneEnterFailByGuildRanking;
    }

    /// <summary>The boss at the stage's war-boss marker (BossPosId has no coordinate column); without one, in the defenders' camp.</summary>
    public async Task OnBattleStartAsync(GuildWarBattle battle)
    {
        if (Row(battle.SiteId) is not { } row)
        {
            return;
        }

        var defenseEntry = battle.Entries.GetValueOrDefault(GuildWarRules.CampDefense) ?? battlefields.Warps.StartOf(battle.StageId);
        var bossSpot = GuildWarSpots.Marker(guilds.Data, battle.StageId, WaypointSubType.WarBoss) ?? GuildWarSpots.Of(defenseEntry);
        if (bossSpot is null)
        {
            return;
        }

        var bossId = row.Int("Bossid");
        var boss = new GuildWarObjective
        {
            Role = GuildWarObjectiveRole.Boss,
            MonsterId = bossId,
            Camp = GuildWarRules.CampDefense,
            Spawn = GuildWarSpots.Point(battle.StageId, bossId, bossSpot),
        };

        await battlefields.AddObjectiveAsync(battle, boss, DefenderOf(battle));
    }

    /// <summary>Every 5 s: the defending dominion changed hands (e.g. a siege) -> the heist ends at once (status 3), no result.</summary>
    public async Task TickAsync(GuildWarBattle battle, long now)
    {
        if (now % OwnerCheckIntervalSeconds != 0 || Row(battle.SiteId) is not { } row)
        {
            return;
        }

        var defender = DefenderOf(battle);
        var owner = await DominionOwnerAsync(row);
        if (owner == defender)
        {
            return;
        }

        log.LogInformation(
            "plunder {Id}: defending guild {Old} lost dominion {Dominion} to {New}, heist ended",
            battle.SiteId,
            defender,
            row.Int("Defender_DominionId"),
            owner);

        var registry = battlefields.Registry;
        registry.Cancel(registry.Current(Kind, battle.SiteId) with { Cycle = battle.Cycle });

        lock (battle.Sync)
        {
            battle.Settled = true;
            battle.Phase = GuildWarPhase.Ended;
            battle.EndsAt = now;
        }

        await wars.CloseBattleAsync(battle);
        await BroadcastStatusAsync(registry.Current(Kind, battle.SiteId));
    }

    public async Task OnObjectiveKilledAsync(
        GuildWarBattle battle,
        GuildWarObjective objective,
        MonsterEntity monster,
        PlayerEntity killer,
        long guildId)
    {
        var user = battle.User(killer.CharacterId, killer.Name, guildId, killer.ClassId);

        if (objective.Role != GuildWarObjectiveRole.Boss)
        {
            user.Add(0, 0, 1, UnixTime.Now);
            return;
        }

        user.Add(0, GuildWarRules.CaptureScore, 1, UnixTime.Now);

        if (battle.CampOf(guildId) != GuildWarRules.CampDefense)
        {
            await wars.EndBattleAsync(battle, guildId);
        }
    }

    /// <summary>
    /// CLIENT_GAME_REQ_PLUNDER_TRAP_BUY: the defending guild buys a trap (Trapid01/02 at Trap0N_EffectLocation), not before
    /// Trap_OpenTime_Minute into the battle when set. Returns (error, seconds until traps may be bought, cooldown left).
    /// </summary>
    public async Task<(PacketError Error, int PossibleRemain, int Remain)> BuyTrapAsync(long characterId, int monsterTid)
    {
        var battle = battlefields.Registry.BattleOf(characterId);
        if (battle is not { Kind: GuildWarKind.Plunder } || !battle.Zone.Players.ContainsKey(characterId))
        {
            return (PacketError.PlunderErrorNotPlunderBattleField, 0, 0);
        }

        if (!battle.Fighting)
        {
            return (PacketError.PlunderFailByInvalidReqInStatus, 0, 0);
        }

        if (Row(battle.SiteId) is not { } row
            || await guilds.MineAsync(characterId) is not (var guild, _)
            || battle.CampOf(guild.Id) != GuildWarRules.CampDefense)
        {
            return (PacketError.PlunderErrorTrapBuyInvalidReq, 0, 0);
        }

        var openAfterSeconds = row.Int("Trap_OpenTime_Minute") * 60L;
        var untilOpen = openAfterSeconds > 0
            ? (int)Math.Max(0, battle.BattleAt + openAfterSeconds - UnixTime.Now)
            : 0;
        if (untilOpen > 0)
        {
            return (PacketError.PlunderErrorTrapBuyPossibleTime, untilOpen, 0);
        }

        var trapSlot = TrapSlot(row, battle.StageId, monsterTid);
        var purchase = await purchases.BuyAsync(battle, guild.Id, monsterTid, GuildWarRules.CampDefense, trapSlot);

        if (purchase.Error == GuildWarPurchaseError.None)
        {
            var notice = new GAME_CLIENT_NTF_PLUNDER_TRAP_BUY
            {
                BuyerUserName = guilds.World.Find(characterId)?.Name ?? "",
                BuyMonsterTid = monsterTid,
            };
            await battle.Zone.SendAllAsync(PacketType.GameClientNtfPlunderTrapBuy, notice);
        }

        return (TrapBuyError(purchase.Error), 0, purchase.RemainSeconds);
    }

    private static PacketError TrapBuyError(GuildWarPurchaseError error) => error switch
    {
        GuildWarPurchaseError.None => PacketError.None,
        GuildWarPurchaseError.AlreadyExists => PacketError.PlunderErrorTrapBuyAlreadyExist,
        GuildWarPurchaseError.Processing => PacketError.PlunderErrorTrapBuyProcessing,
        GuildWarPurchaseError.Cooldown => PacketError.PlunderErrorTrapBuyReproductionCooltime,
        GuildWarPurchaseError.BattleEnding => PacketError.PlunderErrorTrapBuyBattleEndTime,
        _ => PacketError.PlunderErrorTrapBuyInvalidReq,
    };

    private static MonsterSpawnPoint? TrapSlot(CsvRow row, int stageId, int monsterTid)
    {
        for (var slot = 1; slot <= TrapSlotCount; slot++)
        {
            if (row.Int($"Trapid0{slot}") != monsterTid)
            {
                continue;
            }

            var position = GuildWarSpots.Xyz(row[$"Trap0{slot}_EffectLocation"]);
            var yaw = row.Float($"Trap0{slot}_EffectRotationYaw");

            return GuildWarSpots.Point(stageId, monsterTid, position[0], position[1], position[2], yaw);
        }

        return null;
    }

    public async Task SettleAsync(GuildWarBattle battle)
    {
        if (Row(battle.SiteId) is not { } row)
        {
            return;
        }

        var defender = DefenderOf(battle);
        var offenseWon = battle.WinnerGuildId > 0 && battle.WinnerGuildId != defender;
        if (!offenseWon)
        {
            battle.WinnerGuildId = defender;
        }

        var attacker = battle.Users.Values
            .Select(user => user.GuildId)
            .FirstOrDefault(guildId => guildId != defender);
        var loser = offenseWon ? defender : attacker;
        if (!await results.SaveAsync(battle, battle.WinnerGuildId, loser))
        {
            return;
        }

        if (offenseWon)
        {
            await TakeDarksteelAsync(battle, row);
        }

        var money = new GAME_CLIENT_NTF_PLUNDER_MONEY_INFO { BlackIronPlunderTotalCount = PlunderedOf(battle) };
        await battle.Zone.SendAllAsync(PacketType.GameClientNtfPlunderMoneyInfo, money);

        var end = new GAME_CLIENT_NTF_PLUNDER_END_TO_BATTLE_USER
        {
            BattleEndType = offenseWon ? GuildWarRules.CampOffense : GuildWarRules.CampDefense,
        };
        await battle.Zone.SendAllAsync(PacketType.GameClientNtfPlunderEndToBattleUser, end);

        var status = new WORLD_CLIENT_NTF_PLUNDER_INFO { PlunderInfo = await InfoAsync(battle.SiteId) };
        await guilds.World.SendAllAsync(PacketType.WorldClientNtfPlunderInfo, status);
    }

    /// <summary>The boss fell: the killer's guild takes the defender's darksteel tax, up to TaxMoneyMaxCnt.</summary>
    private async Task TakeDarksteelAsync(GuildWarBattle battle, CsvRow row)
    {
        var reward = guilds.Data.Table("GUILD_WAR_PLUNDER_REWARD").Find("Plunder_Rewardid", row.Int("PlunderRewardid"));
        var maxTake = reward?.Long("TaxMoneyMaxCnt") ?? 0;
        var storage = await dominions.CurrencyAsync(row.Int("Defender_DominionId"), DominionService.CoinCostType);

        var taken = Math.Min(maxTake, storage.Amount);
        if (taken <= 0)
        {
            return;
        }

        storage.Amount -= taken;
        await results.AddGuildMoneyAsync(battle.WinnerGuildId, DominionService.CoinCostType, taken);
        battle.AddScore(battle.WinnerGuildId, taken);
    }

    public async Task SendZoneEnterInfoAsync(GuildWarBattle battle, PlayerEntity player, long guildId)
    {
        var notice = new GAME_CLIENT_NTF_PLUNDER_ZONE_ENTER_INFO
        {
            PlunderInfo = await InfoAsync(battle.SiteId),
            GuildCampKind = battle.CampOf(guildId),
            BlackIronPlunderTotalCount = PlunderedOf(battle),
            PlunderRunTimeMinute = Row(battle.SiteId)?.Int("RunTime_Minute") ?? 0,
        };

        var now = UnixTime.Now;
        var traps = battle.Objectives
            .Where(objective => objective.Role == GuildWarObjectiveRole.Weapon)
            .Select(trap => new _plunder_trap_info
            {
                MonsterTid = trap.MonsterId,
                ProductionRemainSecond = (int)Math.Max(0, trap.RespawnAt - now),
            });
        notice.PlunderTrapInfoList.AddRange(traps);

        await player.SendToAsync(PacketType.GameClientNtfPlunderZoneEnterInfo, notice);
    }

    public async Task BroadcastStatusAsync(GuildWarSegment segment)
    {
        var status = new WORLD_CLIENT_NTF_PLUNDER_INFO { PlunderInfo = await InfoAsync(segment.SiteId) };

        await guilds.World.SendAllAsync(PacketType.WorldClientNtfPlunderInfo, status);
    }
}
