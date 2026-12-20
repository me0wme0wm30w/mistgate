using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Game.Guilds;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Altars;

/// <summary>
/// Dark altars (DARKALTAR): during the weekly battle (status 1) the altar monster (Monster_Id) stands on its stage (each world's field
/// zone) at the stage's ALTAROFDARKNESS map marker (WAYPOINT_&lt;stage&gt; subtype 33; Pos_Id has no coordinate column); destroying it
/// ends the battle with the MVP result. Before and after the battle the altar is protected (status 0); sealed (2) before Altar_UnsealTime
/// or by the operator (ServerConfig.GuildWarSealedSites). A destroyed altar regenerates (<see cref="DarkAltarRegen"/>): until then
/// that world gets no altar battle and sees the regeneration time.
/// </summary>
public sealed class DarkAltarWarService(
    GuildWarService wars,
    GuildWarBattlefieldService battlefields,
    GuildWarResultService results,
    GuildService guilds) : IGuildWar
{
    /// <summary>How far from the strong point spot the altar stands on a stage without its marker.</summary>
    private const float FallbackOffset = 600;

    public GuildWarKind Kind => GuildWarKind.DarkAltar;

    public CsvRow? Row(int altarTid) => guilds.Data.Table("DARKALTAR").Find("Altar_Id", altarTid);

    /// <summary>
    /// The altar as one world sees it (0 = the default world): a destroyed altar that has not regenerated yet is protected
    /// with its regeneration time (the map shows "Summoning"); otherwise the war calendar's status.
    /// </summary>
    public async Task<_dark_altar_info> InfoAsync(CsvRow row, int worldId)
    {
        var altarTid = row.Int("Altar_Id");
        var registry = battlefields.Registry;
        var status = registry.StatusOf(Kind, altarTid);
        var regenAt = await RegenAtAsync(row, worldId);

        if (regenAt > 0 && status != GuildWarStatus.DarkAltarSealed)
        {
            status = GuildWarStatus.DarkAltarProtected;
        }

        return new _dark_altar_info
        {
            DarkAltarTid = altarTid,
            DarkAltarStatus = status,
            ThisBattleStartTime = (ulong)registry.BattleStartOf(Kind, altarTid),
            AltarGenTime = (ulong)regenAt,
        };
    }

    /// <summary>When the altar destroyed in a world stands again (unix seconds), 0 = it stands.</summary>
    public async Task<long> RegenAtAsync(CsvRow row, int worldId)
    {
        var world = worldId == 0 ? battlefields.DefaultWorldId : worldId;
        var last = await results.LatestAsync(Kind, row.Int("Altar_Id"), world);
        if (last is not { ObjectiveDestroyed: true })
        {
            return 0;
        }

        var regenAt = DarkAltarRegen.At(battlefields.Registry.Schedule, row, UnixTime.Seconds(last.EndedAt));

        return regenAt > UnixTime.Now ? regenAt : 0;
    }

    /// <summary>A battle opens in every world whose altar stands.</summary>
    public async Task<List<GuildWarBattle>> OpenAsync(GuildWarSegment segment)
    {
        if (Row(segment.SiteId) is not { } row)
        {
            return [];
        }

        var regenerating = new HashSet<int>();
        foreach (var worldId in battlefields.WorldIds)
        {
            if (await RegenAtAsync(row, worldId) > 0)
            {
                regenerating.Add(worldId);
            }
        }

        return battlefields.OpenFieldBattles(segment, row.Int("Stage_Id"), regenerating);
    }

    public async Task OnBattleStartAsync(GuildWarBattle battle)
    {
        var row = Row(battle.SiteId);
        if (row is null)
        {
            return;
        }

        var spot = GuildWarSpots.Marker(guilds.Data, battle.StageId, WaypointSubType.AltarOfDarkness) ?? FallbackSpot(battle.StageId);
        if (spot is null)
        {
            return;
        }

        var monsterId = row.Int("Monster_Id");
        await battlefields.AddObjectiveAsync(battle, new GuildWarObjective
        {
            Role = GuildWarObjectiveRole.Boss,
            MonsterId = monsterId,
            Tid = battle.SiteId,
            Spawn = GuildWarSpots.Point(battle.StageId, monsterId, spot),
        });
        battle.BattleAt = UnixTime.Now;

        await BroadcastInfoAsync(row, battle.WorldId);
    }

    public async Task OnObjectiveKilledAsync(
        GuildWarBattle battle,
        GuildWarObjective objective,
        MonsterEntity monster,
        PlayerEntity killer,
        long guildId)
    {
        var killerStats = battle.User(killer.CharacterId, killer.Name, guildId, killer.ClassId);
        killerStats.Add(0, GuildWarRules.CaptureScore, 1, UnixTime.Now);

        if (objective.Role == GuildWarObjectiveRole.Boss)
        {
            battle.ObjectiveDestroyed = true;
            await wars.EndBattleAsync(battle, guildId);
        }
    }

    public async Task SettleAsync(GuildWarBattle battle)
    {
        var mvp = battle.Mvp();
        if (!await results.SaveAsync(battle, mvp?.GuildId ?? 0, 0))
        {
            return;
        }

        var result = new GAME_CLIENT_NTF_RESULT_DARK_ALTAR_TO_BATTLE_USER
        {
            DarkAltarTid = battle.SiteId,
            MvpUserName = mvp?.Name ?? "",
        };
        await battle.Zone.SendAllAsync(PacketType.GameClientNtfResultDarkAltarToBattleUser, result);

        var row = Row(battle.SiteId);
        if (row is not null)
        {
            await BroadcastInfoAsync(row, battle.WorldId);
        }
    }

    public async Task SendZoneEnterInfoAsync(GuildWarBattle battle, PlayerEntity player, long guildId)
    {
        var row = Row(battle.SiteId);
        if (row is null)
        {
            return;
        }

        var enterInfo = new GAME_CLIENT_NTF_DARK_ALTAR_ZONE_ENTER_INFO
        {
            DarkAltarInfo = await InfoAsync(row, battle.WorldId),
            AltarMonsterUid = battle.Objectives.FirstOrDefault()?.MonsterUid ?? 0,
        };
        await player.SendToAsync(PacketType.GameClientNtfDarkAltarZoneEnterInfo, enterInfo);
    }

    public async Task BroadcastStatusAsync(GuildWarSegment segment)
    {
        if (Row(segment.SiteId) is not { } row)
        {
            return;
        }

        foreach (var worldId in battlefields.WorldIds)
        {
            await BroadcastInfoAsync(row, worldId);
        }
    }

    private async Task BroadcastInfoAsync(CsvRow row, int worldId)
    {
        var notify = new WORLD_CLIENT_NTF_DARK_ALTAR_INFO_TO_ALL_USER { DarkAltarInfo = await InfoAsync(row, worldId) };

        await battlefields.BroadcastAllAsync(PacketType.WorldClientNtfDarkAltarInfoToAllUser, notify, worldId);
    }

    /// <summary>A stage without the marker: next to the stage's strong point spot.</summary>
    private float[]? FallbackSpot(int stageId)
    {
        var strongPoint = guilds.Data.Table("GUILD_WAR_STRONG_POINT").Rows
            .FirstOrDefault(row => row.Int("StageId") == stageId);

        var location = strongPoint is null
            ? null
            : battlefields.Warps.Location(strongPoint.Int("OccupationGuildWarpLocationId"));

        var spot = GuildWarSpots.Of(location ?? battlefields.Warps.StartOf(stageId));

        return spot is null ? null : [spot[0] + FallbackOffset, spot[1], spot[2]];
    }
}
