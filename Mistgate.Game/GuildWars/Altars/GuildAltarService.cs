using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Dominions;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Game.Guilds;
using Mistgate.Game.Warp;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Altars;

/// <summary>
/// Guild altars (GUILD_WAR_ALTAR) and sanctums (GUILD_WAR_SANCTUM) have no schedule: their monster stands on the stage at
/// its map marker (or near the stage start point). Killing it occupies the altar (dominion row keyed by the altar stage)
/// or the sanctum (for a lifetime that grows with the guild's development level), announced to everyone; the monster is
/// back <see cref="GuildWarRules.FieldOccupyRespawnSeconds"/> later.
/// </summary>
public sealed class GuildAltarService(
    GuildService guilds,
    DominionOwnershipService ownership,
    GuildDevelopService develop,
    MonsterAiRegistry monsters,
    WarpService warps,
    ILogger<GuildAltarService> log)
{
    private const uint StatusOccupied = 1;
    private const int StartPointOffset = 300;

    // Guardian respawn times after a capture. Restart: transient; the guardians stand again when the zone is next used.
    private static readonly ConcurrentDictionary<(long Zone, int Key), long> RespawnAt = new();

    private GameTables Data => guilds.Data;

    public CsvRow? AltarOfStage(int stageId) => Data.Table("GUILD_WAR_ALTAR").Find("StageId", stageId);

    public CsvRow? SanctumOfStage(int stageId)
    {
        var stage = Data.Table("STAGE").Find("StageID", stageId);
        var sanctumId = stage?.Int("GuildSanctumId") ?? 0;

        return sanctumId > 0 ? Data.Table("GUILD_WAR_SANCTUM").Find("GuildSanctumId", sanctumId) : null;
    }

    /// <summary>Make sure the stage's altar / sanctum monster stands (spawned on the first visit, back after a capture).</summary>
    public async Task EnsureAsync(Zone zone)
    {
        if (zone.Instanced)
        {
            return;
        }

        foreach (var (row, monsterColumn, key) in Occupations(zone.StageId))
        {
            var monsterId = row.Int(monsterColumn);
            if (monsterId <= 0 || zone.Monsters.Values.Any(monster => monster.MonsterId == monsterId && !monster.Dead))
            {
                continue;
            }

            if (RespawnAt.TryGetValue((zone.Uid, key), out var respawnAt) && respawnAt > UnixTime.Now)
            {
                continue;
            }

            if (SpotOf(zone.StageId, key) is not { } spot)
            {
                continue;
            }

            await monsters.SpawnAsync(zone, GuildWarSpots.Point(zone.StageId, monsterId, spot));
        }
    }

    /// <summary>Kill hook: the killer's guild occupies the altar / sanctum whose monster fell.</summary>
    public async Task OnKillAsync(Zone zone, MonsterEntity monster, PlayerEntity killer)
    {
        foreach (var (row, monsterColumn, key) in Occupations(zone.StageId))
        {
            if (row.Int(monsterColumn) != monster.MonsterId)
            {
                continue;
            }

            if (await guilds.MineAsync(killer.CharacterId) is not (var guild, _))
            {
                return;
            }

            RespawnAt[(zone.Uid, key)] = UnixTime.Now + GuildWarRules.FieldOccupyRespawnSeconds;

            await ownership.TransferAsync(Math.Abs(key), guild.Id);

            var isAltar = key > 0;
            if (isAltar)
            {
                await AnnounceAltarAsync(key, guild);
            }
            else
            {
                await AnnounceSanctumAsync(row, -key, guild);
            }

            log.LogInformation(
                "guild war: {What} {Key} occupied by guild {Guild} ({Name})",
                isAltar ? "altar" : "sanctum",
                Math.Abs(key),
                guild.Id,
                killer.Name);
        }
    }

    /// <summary>The stage's altar (key = stage id) and sanctum (key = -sanctum id) with their monster column.</summary>
    private IEnumerable<(CsvRow Row, string MonsterColumn, int Key)> Occupations(int stageId)
    {
        if (AltarOfStage(stageId) is { } altar)
        {
            yield return (altar, "Altar_MonsterId", stageId);
        }

        if (SanctumOfStage(stageId) is { } sanctum)
        {
            yield return (sanctum, "Sanctum_Monsterid", -sanctum.Int("GuildSanctumId"));
        }
    }

    /// <summary>Where an altar (key &gt; 0) / sanctum (key &lt; 0) monster stands: its map marker, else next to the stage start point.</summary>
    private float[]? SpotOf(int stageId, int key)
    {
        var markerType = key > 0 ? WaypointSubType.BlackDragonAltar : WaypointSubType.Sanctuary;
        if (GuildWarSpots.Marker(Data, stageId, markerType) is { } marker)
        {
            return marker;
        }

        if (warps.StartOf(stageId) is not { } start)
        {
            return null;
        }

        return [start.X + StartPointOffset, start.Y + StartPointOffset, start.Z];
    }

    private Task AnnounceAltarAsync(int stageId, Guild guild)
    {
        var notice = new WORLD_CLIENT_NTF_ALTAR_INFO_TO_ALL_USER
        {
            AltarInfo = new _altar_info
            {
                AltarStageTid = stageId,
                AltarStatus = StatusOccupied,
                OccupationGuildInfo = GuildService.Simple(guild),
                OccupyGuildWorldId = (uint)guild.WorldId,
                OccupyTime = (ulong)UnixTime.Now,
            },
        };

        return guilds.World.SendAllAsync(PacketType.WorldClientNtfAltarInfoToAllUser, notice);
    }

    private async Task AnnounceSanctumAsync(CsvRow row, int sanctumId, Guild guild)
    {
        var developLevel = 0;
        if (row.Int("NeedGuildDevId") is > 0 and var developId)
        {
            var development = await develop.FindAsync(guild.Id, developId);
            developLevel = development?.Level ?? 0;
        }

        var lifetime = row.Long("SanctumLifeTime") + developLevel * row.Long("SanctumLifeTime_DevLevelValue");
        var now = UnixTime.Now;

        var notice = new WORLD_CLIENT_NTF_SANCTUM_OCCUPY_TO_ALL_USER
        {
            SanctumInfo = new _sanctum_info
            {
                SanctumStageTid = sanctumId,
                SanctumStatus = StatusOccupied,
                OccupationGuildInfo = GuildService.Simple(guild),
                OccupyTime = (ulong)now,
                SanctumLifeEndTime = (ulong)(now + lifetime),
            },
        };

        await guilds.World.SendAllAsync(PacketType.WorldClientNtfSanctumOccupyToAllUser, notice);
    }
}
