using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Combat.Monsters;

/// <summary>
/// Entry point of the monster simulation for every zone a player entered: spawning (<see cref="MonsterSpawnRegistry"/>: quest/file
/// spawn points + field fill when terrain is known), and a 250 ms tick (<see cref="MonsterTickRegistry"/>, started lazily on
/// first zone use) running each monster's MONSTER_FSM (<see cref="MonsterStateMachineRegistry"/>), the attack rotation
/// (<see cref="MonsterStrikeRegistry"/>), body clean-up and capped respawn. Everything a monster does is sent zone-wide.
/// Restart: transient; monsters spawn fresh (scheduled and coop bosses are restored by their own registries).
/// </summary>
public sealed class MonsterAiRegistry(
    MonsterZoneRegistry zones,
    MonsterSpawnRegistry spawns,
    MonsterTickRegistry tick,
    PlayerCombatProfileRegistry profiles,
    PlayerDeathRegistry deaths)
{
    public IEnumerable<Zone> Zones => zones.Zones;

    public Zone? ZoneOf(PlayerEntity player) => zones.ZoneOf(player);

    public MonsterEntity? Find(PlayerEntity player, ulong monsterUid) => zones.Find(player, monsterUid);

    /// <summary>Stop simulating a destroyed instance zone (Game.Instances.InstanceRegistry).</summary>
    public void Forget(long zoneUid) => zones.Forget(zoneUid);

    /// <summary>
    /// Hooked from <see cref="WorldService.EnterAsync"/> (every END_LOADING, so also after same- and cross-stage warps):
    /// spawn the zone once, then show its monsters.
    /// </summary>
    public async Task OnPlayerEnteredAsync(PlayerEntity player, Zone zone)
    {
        if (zones.TryAdd(zone))
        {
            spawns.SpawnZone(zone);
        }

        tick.StartTick();
        await profiles.RefreshAsync(player);

        var visible = zone.Monsters.Values
            .Where(monster => !monster.Despawned && !monster.Dead && zone.Aoi.InView(player.Position, monster.Position))
            .ToList();

        foreach (var monster in visible)
        {
            await player.SendToAsync(PacketType.GameClientAppearNpc, monster.ToAppear(created: false));
        }
    }

    public void SetProfile(long characterId, CharacterStats stats) => profiles.SetProfile(characterId, stats);

    /// <summary>Apply a player's hit. Killed is true only for the hit that killed the monster.</summary>
    public DamageResult Damage(MonsterEntity monster, long characterId, long amount, bool critical) =>
        MonsterDamage.Apply(monster, characterId, amount, critical);

    // ---- scripted spawns (guild war objectives) ------------------------------------------------------------------

    /// <summary>
    /// Take over a zone whose monsters are placed by a script (guild war battlefields, Game.GuildWars): it is simulated like any
    /// zone but gets no table / generated spawns.
    /// </summary>
    public void Adopt(Zone zone)
    {
        zones.TryAdd(zone);
        tick.StartTick();
    }

    /// <summary>Spawn one monster of <paramref name="spawnPoint"/> now and show it to the players in view. Null = unknown monster.</summary>
    public async Task<MonsterEntity?> SpawnAsync(Zone zone, MonsterSpawnPoint spawnPoint, int hp = 0)
    {
        // a field zone nobody visited yet gets its regular spawns first (scripted battlefields were adopted empty)
        if (zones.TryAdd(zone) && !zone.Instanced)
        {
            spawns.SpawnZone(zone);
        }

        tick.StartTick();

        if (spawns.Create(zone, spawnPoint) is not { } monster)
        {
            return null;
        }

        if (hp > 0)
        {
            monster.Hp = Math.Min(hp, monster.MaxHp);
        }

        await zone.SendAllAsync(PacketType.GameClientAppearNpc, monster.ToAppear(created: true));

        return monster;
    }

    /// <summary>Remove a monster from its zone at once (DISAPPEAR to those who saw it).</summary>
    public async Task DespawnAsync(Zone zone, ulong monsterUid)
    {
        if (!zone.Monsters.TryRemove(monsterUid, out var monster))
        {
            return;
        }

        if (!monster.Despawned)
        {
            await zone.SendAllAsync(PacketType.GameClientDisappearEntity, monster.ToDisappear(reason: 0));
        }
    }

    // ---- deaths --------------------------------------------------------------------------------------------------

    /// <summary>A player died to something other than a monster strike (buff DoT): attacker by entity type / uid.</summary>
    public Task PlayerDiedAsync(Zone zone, PlayerEntity victim, int attackerType, ulong attackerUid) =>
        deaths.PlayerDiedAsync(zone, victim, attackerType, attackerUid);

    // ---- geometry ------------------------------------------------------------------------------------------------

    public static float Dist(_vector3 from, _vector3 to) => PlanarMath.Dist(from, to);
}
