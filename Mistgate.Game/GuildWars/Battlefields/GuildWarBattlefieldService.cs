using Microsoft.Extensions.Logging;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Warp;
using Mistgate.Game.World;
using Mistgate.Game.WorldServers;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Battlefields;

/// <summary>
/// Building blocks of a battlefield shared by every war: battlefield instances of a stage, field fights on each world's
/// shared zone, camp entry spots (WARP_LOCATION) and the objective monsters ((re)spawn / despawn).
/// </summary>
public sealed class GuildWarBattlefieldService(
    GuildWarRegistry registry,
    WorldService world,
    WarpService warps,
    MonsterAiRegistry monsters,
    WorldRegistry worlds,
    ILogger<GuildWarBattlefieldService> log)
{
    public GuildWarRegistry Registry => registry;

    public WarpService Warps => warps;

    public WorldService World => world;

    public MonsterAiRegistry Monsters => monsters;

    public int DefaultWorldId => worlds.Default.Id;

    public IEnumerable<int> WorldIds => worlds.All.Select(worldServer => worldServer.Id);

    /// <summary>
    /// A battlefield instance of a stage (tournament / sabuk / siege / plunder): its own zone, no table spawns.
    /// </summary>
    public GuildWarBattle NewInstanceBattle(
        GuildWarSegment segment,
        int stageId,
        int slot,
        bool openEntry,
        int worldId = 0)
    {
        var (id, zone) = registry.CreateZone(stageId);

        return new GuildWarBattle
        {
            Id = id,
            Kind = segment.Kind,
            SiteId = segment.SiteId,
            Round = segment.Round,
            StageId = stageId,
            Zone = zone,
            Instanced = true,
            Slot = slot,
            Cycle = segment.Cycle,
            BattleAt = segment.BattleStart,
            EndsAt = segment.BattleEnd,
            Forced = segment.Forced,
            OpenEntry = openEntry,
            WorldId = worldId,
        };
    }

    /// <summary>
    /// Field fights (strong point, dark altar): one per world (except <paramref name="skippedWorlds"/>), on that world's shared
    /// zone of the stage.
    /// </summary>
    public List<GuildWarBattle> OpenFieldBattles(GuildWarSegment segment, int stageId, ISet<int>? skippedWorlds = null)
    {
        var battles = new List<GuildWarBattle>();

        foreach (var worldServer in worlds.All.Where(worldServer => skippedWorlds?.Contains(worldServer.Id) != true))
        {
            var battle = new GuildWarBattle
            {
                Id = registry.NewBattleId(),
                Kind = segment.Kind,
                SiteId = segment.SiteId,
                Round = segment.Round,
                StageId = stageId,
                Zone = world.ZoneFor(worldServer.Id, stageId),
                WorldId = worldServer.Id,
                Cycle = segment.Cycle,
                BattleAt = segment.BattleStart,
                EndsAt = segment.BattleEnd,
                Forced = segment.Forced,
                OpenEntry = true,
            };

            registry.Add(battle);
            battles.Add(battle);
        }

        return battles;
    }

    /// <summary>Camp entry spot from a WARP_LOCATION on the battle's stage.</summary>
    public void SetEntry(GuildWarBattle battle, int camp, int warpId)
    {
        var location = warps.Location(warpId);

        if (location is not null && location.StageId == battle.StageId)
        {
            battle.Entries[camp] = location;
        }
    }

    /// <summary>
    /// Add an objective to a battle and spawn its monster now (null when the monster has no MONSTER row).
    /// </summary>
    public async Task<GuildWarObjective?> AddObjectiveAsync(GuildWarBattle battle, GuildWarObjective objective, long ownerGuildId = 0)
    {
        lock (battle.Sync)
        {
            battle.Objectives.Add(objective);
        }

        await RespawnObjectiveAsync(battle, objective, ownerGuildId);

        return objective.MonsterUid == 0 ? null : objective;
    }

    /// <summary>(Re)spawn an objective's monster (old body removed), held by <paramref name="ownerGuildId"/>.</summary>
    public async Task RespawnObjectiveAsync(
        GuildWarBattle battle,
        GuildWarObjective objective,
        long ownerGuildId,
        int hp = 0)
    {
        if (objective.MonsterUid != 0)
        {
            await monsters.DespawnAsync(battle.Zone, objective.MonsterUid);
        }

        objective.MonsterUid = 0;
        objective.Destroyed = false;
        objective.OwnerGuildId = ownerGuildId;
        objective.OwnedSince = UnixTime.Now;

        var monster = await monsters.SpawnAsync(battle.Zone, objective.Spawn, hp);
        if (monster is null)
        {
            log.LogWarning(
                "guild war: battle {Id}: monster {Monster} has no MONSTER row",
                battle.Id,
                objective.MonsterId);
            return;
        }

        objective.MonsterUid = monster.Uid;
    }

    /// <summary>Remove every objective monster of a finished battle.</summary>
    public async Task DespawnObjectivesAsync(GuildWarBattle battle)
    {
        var spawned = battle.Objectives.ToList().Where(objective => objective.MonsterUid != 0);

        foreach (var objective in spawned)
        {
            await monsters.DespawnAsync(battle.Zone, objective.MonsterUid);
        }
    }

    public Task DespawnAsync(GuildWarBattle battle, ulong monsterUid) => monsters.DespawnAsync(battle.Zone, monsterUid);

    public Task BroadcastAllAsync(PacketType id, Google.Protobuf.IMessage message, int worldId = 0)
    {
        return world.SendAllAsync(id, message, worldId);
    }
}
