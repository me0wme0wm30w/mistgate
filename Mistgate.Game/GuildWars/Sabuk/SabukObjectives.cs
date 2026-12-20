using Mistgate.Game.Combat;
using Mistgate.Game.Dominions;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Sabuk;

/// <summary>
/// Places the monsters of a Sabuk field: the capture monster and the outposts when the fighting starts, the buff monsters
/// (guardians) BuffMonster_OpenTimeSec into the battle.
/// </summary>
internal sealed class SabukObjectives(
    GuildWarBattlefieldService battlefields,
    SabukInfoService info,
    DominionService dominions,
    GameTables data)
{
    public const int CastleRound = 3;
    public const int CampCount = 4;

    private const int GuardianSpotCount = 4;
    private const long DefaultOutpostCooldownSeconds = 180;

    /// <summary>Where the capture monster stands when the stage has no marker and no capture warp.</summary>
    private static readonly float[] MapCentre = [0f, 0f, 105f];

    /// <summary>The capture monster (R3: held by the castle owner when it fights) and the outposts.</summary>
    public async Task SpawnAtStartAsync(GuildWarBattle battle, CsvRow roundRow)
    {
        var captureMonster = roundRow.Int("CaptureMonsterId");
        var capturePoint = CapturePoint(battle.StageId, roundRow);

        var castleOwner = battle.Round == CastleRound ? await CastleOwnerAsync() : 0;
        battle.HolderGuildId = castleOwner != 0 && battle.Guilds.ContainsKey(castleOwner) ? castleOwner : 0;

        var capture = new GuildWarObjective
        {
            Role = GuildWarObjectiveRole.Capture,
            MonsterId = captureMonster,
            Tid = battle.Slot,
            Spawn = GuildWarSpots.Point(battle.StageId, captureMonster, capturePoint[0], capturePoint[1], capturePoint[2]),
        };
        await battlefields.AddObjectiveAsync(battle, capture, battle.HolderGuildId);

        await SpawnOutpostsAsync(battle, roundRow);
    }

    /// <summary>Buff monsters at GuardianLocation0N, announced with their spawn point.</summary>
    public async Task SpawnGuardiansAsync(GuildWarBattle battle, CsvRow roundRow)
    {
        var guardianMonsters = GuildWarSpots.Ints(roundRow["GuardianMonsterId"]);
        if (guardianMonsters.Count == 0)
        {
            return;
        }

        for (var spot = 1; spot <= GuardianSpotCount; spot++)
        {
            var position = GuildWarSpots.Xyz(roundRow[$"GuardianLocation0{spot}_Location"]);
            if (GuildWarSpots.IsZero(position))
            {
                continue;
            }

            var monsterId = guardianMonsters[(spot - 1) % guardianMonsters.Count];
            var guardian = new GuildWarObjective
            {
                Role = GuildWarObjectiveRole.Guardian,
                MonsterId = monsterId,
                Tid = roundRow.Int($"GuardianGenPos0{spot}"),
                Spawn = GuildWarSpots.Point(battle.StageId, monsterId, position[0], position[1], position[2]),
                RespawnSeconds = roundRow.Long("BuffMonster_RegenTimeSec"),
            };

            var spawned = await battlefields.AddObjectiveAsync(battle, guardian);
            if (spawned is not null)
            {
                await SendGuardianInfoAsync(battle, spawned, 0);
            }
        }
    }

    public static Task SendGuardianInfoAsync(GuildWarBattle battle, GuildWarObjective guardian, long regenAt)
    {
        var notice = new GAME_CLIENT_NTF_SABUK_BUFF_MONSTER_INFO
        {
            BuffMonsterInfo = new _sabuk_buff_monster_info
            {
                GenPosId = guardian.Tid,
                MonsterTid = guardian.MonsterId,
                RegenTime = (ulong)regenAt,
            },
        };

        return battle.Zone.SendAllAsync(PacketType.GameClientNtfSabukBuffMonsterInfo, notice);
    }

    /// <summary>The stage's capture marker; without one, where its holders warp in, else the map centre.</summary>
    private float[] CapturePoint(int stageId, CsvRow roundRow)
    {
        var marker = GuildWarSpots.Marker(data, stageId, WaypointSubType.SabukWarCapture);
        if (marker is not null)
        {
            return marker;
        }

        var captureWarp = battlefields.Warps.Location(roundRow.Int("Capture_EnterWarpLocationId"));

        return GuildWarSpots.Of(captureWarp) ?? MapCentre;
    }

    private async Task<long> CastleOwnerAsync()
    {
        var castleId = info.Row?.Int("R3_WinRewardDominionId") ?? 0;
        var castle = await dominions.FindAsync(castleId);

        return castle?.OwnerGuildId ?? 0;
    }

    private async Task SpawnOutpostsAsync(GuildWarBattle battle, CsvRow roundRow)
    {
        var outpostMonster = roundRow.Int("OutPostMonsterId");
        var outpostSpot = GuildWarSpots.Xyz(roundRow["OutPostLocation"]);

        if (outpostMonster > 0 && !GuildWarSpots.IsZero(outpostSpot))
        {
            var outpost = new GuildWarObjective
            {
                Role = GuildWarObjectiveRole.Outpost,
                MonsterId = outpostMonster,
                Spawn = GuildWarSpots.Point(battle.StageId, outpostMonster, outpostSpot[0], outpostSpot[1], outpostSpot[2]),
                RespawnSeconds = OutpostCooldown(roundRow.Int("OutPostObjectId")),
            };
            await battlefields.AddObjectiveAsync(battle, outpost);
        }

        for (var camp = 1; camp <= CampCount; camp++)
        {
            var campMonster = roundRow.Int($"R3Camp0{camp}_OutPostMonsterId");
            var campSpot = GuildWarSpots.Xyz(roundRow[$"R3Camp0{camp}_Location"]);

            if (campMonster <= 0 || GuildWarSpots.IsZero(campSpot))
            {
                continue;
            }

            var campOutpost = new GuildWarObjective
            {
                Role = GuildWarObjectiveRole.Outpost,
                MonsterId = campMonster,
                Tid = camp,
                Camp = camp,
                Spawn = GuildWarSpots.Point(battle.StageId, campMonster, campSpot[0], campSpot[1], campSpot[2]),
                RespawnSeconds = OutpostCooldown(roundRow.Int($"R3Camp0{camp}_OutPostObjectId")),
            };
            var campGuild = battle.Guilds.FirstOrDefault(entry => entry.Value == camp).Key;

            await battlefields.AddObjectiveAsync(battle, campOutpost, campGuild);
        }
    }

    private long OutpostCooldown(int objectId)
    {
        var cooldown = data.Table("GUILD_WAR_OBJECT").Find("ObjectID", objectId)?.Long("OutPostCooltimeSec") ?? 0;

        return cooldown > 0 ? cooldown : DefaultOutpostCooldownSeconds;
    }
}
