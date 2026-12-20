using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Mistgate.Game.Buffs;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.DeadValley;

/// <summary>
/// The Great Lightning Circle of running Dead Valley battles (<see cref="DeadValleyLightningRulesRegistry"/>), one step
/// per second of battle time from <see cref="DeadValleyWaveRegistry"/>:
///  - when a phase's moment comes, its "Transparent Monster" helper appears at the valley centre; from the next second
///    it takes its own buff every second until it is gone (killed by it, or by fighters);
///  - then the phase's circles stand on their spots and strike for the rest of the battle: every cast is the attack
///    chain of the circle, one link per second (GAME_CLIENT_ATTACK_NPC zone-wide), and every link puts the attack's buff
///    on each fighter of the battle inside the area (the flat damage of the buff, through the ordinary buff damage and death path: a
///    death to the lightning is a death to a monster, so it earns no player points and is not in the kill feed);
///  - the areas of earlier phases keep striking, so the damage area only grows;
///  - when the battle time is over, or the battle is dropped, the helpers and circles leave the zone.
/// Restart: transient; a battle carries on from the clock, and the circles of the phases already past stand again at
/// once (no helper).
/// </summary>
public sealed class DeadValleyLightningRegistry(
    DeadValleyLightningRulesRegistry lightningRules,
    DeadValleyRulesRegistry rules,
    MonsterAiRegistry monsters,
    BuffAttachRegistry buffs,
    CombatStateRegistry combat,
    ILogger<DeadValleyLightningRegistry> log)
{
    private const string Source = "dead valley lightning";

    private readonly ConcurrentDictionary<long, DeadValleyLightningState> _states = new();

    /// <summary>The battle of the zone is over: its helpers and circles leave the zone.</summary>
    public async Task EndAsync(long zoneUid, Zone? zone)
    {
        if (_states.TryRemove(zoneUid, out var state) && zone is not null)
        {
            await ClearAsync(zone, state);
        }
    }

    /// <summary>The circles standing in the zone (none before the first phase).</summary>
    public IReadOnlyList<DeadValleyLightningStriker> Strikers(long zoneUid) =>
        _states.TryGetValue(zoneUid, out var state) ? state.Strikers.Select(entry => entry.Striker).ToList() : [];

    /// <summary>
    /// One second of <paramref name="battle"/> in <paramref name="zone"/> with <paramref name="remaining"/> seconds left; a
    /// new battle in the zone starts its own lightning (the last one's leaves the zone).
    /// </summary>
    public async Task TickAsync(DeadValleyBattle battle, Zone zone, long remaining)
    {
        var state = _states.GetOrAdd(zone.Uid, _ => new DeadValleyLightningState(battle, remaining));
        if (!ReferenceEquals(state.Battle, battle))
        {
            await ClearAsync(zone, state);
            state = new DeadValleyLightningState(battle, remaining);
            _states[zone.Uid] = state;
        }

        if (remaining >= state.LastRemaining)
        {
            return;
        }

        state.LastRemaining = remaining;

        // the battle time is over: the lightning leaves and nothing more begins
        if (remaining <= 0)
        {
            await ClearAsync(zone, state);
            return;
        }

        await WearHelpersAsync(zone, state, remaining);
        await BeginDueAsync(zone, state, remaining);
        await StrikeAsync(zone, state, remaining);
    }

    /// <summary>Every helper and circle of the battle leaves the zone; no phase begins any more.</summary>
    private async Task ClearAsync(Zone zone, DeadValleyLightningState state)
    {
        var standing = state.Helpers.Values.Concat(state.Strikers.Select(entry => entry.Uid)).ToList();

        state.Begun.UnionWith(Enumerable.Range(0, lightningRules.Phases.Count));
        state.Helpers.Clear();
        state.Strikers.Clear();

        foreach (var uid in standing)
        {
            await monsters.DespawnAsync(zone, uid);
        }
    }

    private async Task BeginDueAsync(Zone zone, DeadValleyLightningState state, long remaining)
    {
        var phases = lightningRules.Phases;

        for (var index = 0; index < phases.Count; index++)
        {
            var phase = phases[index];
            if (phase.RemainingSeconds < remaining || !state.Begun.Add(index))
            {
                continue;
            }

            // a phase that came while the server was down strikes at once
            var missed = phase.RemainingSeconds > state.FirstRemaining;
            var helper = missed || phase.HelperMonsterId == 0 ? null : await PlaceHelperAsync(zone, phase);

            if (helper is null)
            {
                await StartStrikingAsync(zone, state, index, remaining);
                continue;
            }

            state.Helpers[index] = helper.Uid;
            log.LogInformation("dead valley: zone {Zone} lightning phase {Phase} announced", zone.Uid, index + 1);
        }
    }

    private async Task<MonsterEntity?> PlaceHelperAsync(Zone zone, DeadValleyLightningPhase phase)
    {
        var spot = lightningRules.HelperSpot;
        var point = new MonsterSpawnPoint(
            rules.StageId,
            phase.HelperMonsterId,
            spot[0],
            spot[1],
            spot[2],
            0,
            1,
            MonsterSpawnPoint.NoRespawn,
            Source,
            Inert: true);

        return await monsters.SpawnAsync(zone, point);
    }

    /// <summary>Each helper takes its own buff; a helper that is gone hands over to its phase's circles.</summary>
    private async Task WearHelpersAsync(Zone zone, DeadValleyLightningState state, long remaining)
    {
        foreach (var (index, uid) in state.Helpers.ToList())
        {
            var phase = lightningRules.Phases[index];

            if (zone.Monsters.GetValueOrDefault(uid) is { Dead: false } helper && phase.HelperBuffId > 0)
            {
                var caster = new BuffCaster(EntityTypes.Monster, uid, helper.Template.Attack);
                await buffs.AttachAsync(BuffRegistry.Monster(uid), phase.HelperBuffId, 1, caster, zone.Uid);

                if (!helper.Dead)
                {
                    continue;
                }
            }

            state.Helpers.Remove(index);
            await StartStrikingAsync(zone, state, index, remaining);
        }
    }

    private async Task StartStrikingAsync(Zone zone, DeadValleyLightningState state, int index, long remaining)
    {
        var phase = lightningRules.Phases[index];
        state.StrikingSince[index] = remaining;

        foreach (var striker in phase.Strikers)
        {
            if (await monsters.SpawnAsync(zone, striker.SpawnPoint(rules.StageId)) is { } monster)
            {
                state.Strikers.Add((monster.Uid, index, striker));
            }
        }

        log.LogInformation(
            "dead valley: zone {Zone} lightning phase {Phase} strikes ({Circles} circles)",
            zone.Uid,
            index + 1,
            phase.Strikers.Count);
    }

    /// <summary>One link of every circle's cast: its ATTACK_NPC, then its buffs on every player inside its area.</summary>
    private async Task StrikeAsync(Zone zone, DeadValleyLightningState state, long remaining)
    {
        foreach (var (uid, index, striker) in state.Strikers.ToList())
        {
            if (zone.Monsters.GetValueOrDefault(uid) is not { Dead: false } monster)
            {
                continue;
            }

            var chain = striker.Attack.Chain;
            var link = (int)((state.StrikingSince[index] - remaining) % chain.Length);
            await zone.SendAllAsync(PacketType.GameClientAttackNpc, AttackPacket(monster, chain[link], link > 0));

            var victims = zone.Players.Values
                .Where(player => player.Hp > 0 && striker.Covers(player.Position))
                .Where(player => !combat.IsInvincible(player.CharacterId) && Fights(state.Battle, player.CharacterId))
                .ToList();
            var caster = new BuffCaster(EntityTypes.Monster, uid, monster.Template.Attack, (uint)chain[link]);

            foreach (var victim in victims)
            {
                foreach (var buffId in striker.Attack.Buffs)
                {
                    await buffs.AttachAsync(BuffRegistry.Player(victim.CharacterId), buffId, 1, caster, zone.Uid);
                }
            }
        }
    }

    /// <summary>The character is a fighter of the battle whose battle time still runs.</summary>
    private static bool Fights(DeadValleyBattle battle, long characterId)
    {
        lock (battle)
        {
            return battle.Find(characterId) is { Finished: false };
        }
    }

    private static _packet_s_attackNpc AttackPacket(MonsterEntity monster, int attackId, bool linked) => new()
    {
        NpcUid = monster.Uid,
        AttackId = attackId,
        CurPos = monster.Position,
        DestPos = monster.Position,
        IsLinkAttack = linked,
        Degree = monster.Degree,
    };
}
