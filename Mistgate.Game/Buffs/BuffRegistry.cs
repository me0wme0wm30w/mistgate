using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Buffs;

/// <summary>
/// Entry point of the buff system for the rest of the server. Live buffs of every entity (players by character id, monsters by
/// entity uid), driven by BUFF:
///  - attach (<see cref="BuffAttachRegistry"/>, rules in <see cref="BuffAttachRules"/>): debuff probability with BuffArmorType
///    stats, blocking states, UpdateRule / stacking / refresh / replace, detachBuffID, dispel / cleanse states, BUFF_OVERLAPCALL;
///    GAME_CLIENT_ATTACH_BUFF goes to the entity and everyone who sees it (not for refused / ignored applications);
///  - effects: STATUS modifiers feed CharacterStatsService (<see cref="CollectStats"/>) and monster damage
///    (<see cref="StatsOf"/>); 20xx effects heal / damage once (BuffType 0) or every second (BuffType 2) (<see cref="BuffEffectRegistry"/>); 40xx states
///    are queried by combat (<see cref="HasState"/>, <see cref="AbsorbDamage"/>);
///  - expiry (GAME_CLIENT_DETACH_BUFF), removal on death (KeepType_Die 0) and on stage change (KeepType_StageOut 0);
///  - buffs with KeepType_LogOut 1 are saved to character_buff on leave and restored on the next login
///    (<see cref="BuffPersistenceRegistry"/>);
///  - the full list (GAME_CLIENT_BUFF_LIST) is re-sent on every zone enter and carried by APPEAR_USER / APPEAR_NPC.
/// A 250 ms loop (<see cref="BuffClockRegistry"/>, started on first use) runs expiry, periodic ticks, stat refreshes and saves.
/// </summary>
public sealed class BuffRegistry
{
    public const int TickMs = 250;

    /// <summary>Periodic (BuffType 2) effects apply once per second ("per sec" tooltips).</summary>
    public static readonly TimeSpan PeriodicInterval = TimeSpan.FromSeconds(1);

    private readonly BuffDataRegistry _defs;
    private readonly BuffStateRegistry _state;
    private readonly BuffViewRegistry _views;
    private readonly BuffAttachRegistry _attach;
    private readonly BuffDetachRegistry _detach;
    private readonly BuffAbsorbRegistry _absorb;
    private readonly BuffSessionRegistry _sessions;
    private readonly BuffPersistenceRegistry _persistence;

    public BuffRegistry(
        BuffDataRegistry defs,
        BuffStateRegistry state,
        BuffViewRegistry views,
        BuffAttachRegistry attach,
        BuffDetachRegistry detach,
        BuffAbsorbRegistry absorb,
        BuffSessionRegistry sessions,
        BuffPersistenceRegistry persistence)
    {
        _defs = defs;
        _state = state;
        _views = views;
        _attach = attach;
        _detach = detach;
        _absorb = absorb;
        _sessions = sessions;
        _persistence = persistence;

        EntityBuffs.Provider = views.Views;
    }

    public BuffDataRegistry Data => _defs;

    public static AoiKey Player(long characterId) => new(EntityTypes.User, (ulong)characterId);

    public static AoiKey Monster(ulong monsterUid) => new(EntityTypes.Monster, monsterUid);

    // ================================================================ queries

    public IReadOnlyList<ActiveBuff> List(AoiKey key) => _state.List(key);

    public bool Has(AoiKey key, int buffId) => _state.Has(key, buffId);

    /// <summary>True when any active buff of the entity carries one of the 40xx states.</summary>
    public bool HasState(AoiKey key, params int[] states) => _state.HasState(key, states);

    /// <summary>Sum of the values of a 40xx state over the active buffs.</summary>
    public long StateValue(AoiKey key, int state) => _state.StateValue(key, state);

    /// <summary>STATUS modifiers of an entity's buffs (monsters: applied by DamageFormula).</summary>
    public IReadOnlyDictionary<int, long> StatsOf(AoiKey key) => _state.StatsOf(key);

    /// <summary>
    /// Buff stat source of CharacterStatsService: STATUS effects (x stacks) and the passives (BUFF.PassiveID) of active buffs.
    /// </summary>
    public void CollectStats(long characterId, StatAccumulator accumulator) =>
        _state.Collect(Player(characterId), accumulator);

    /// <summary>Last computed stats of an online character (heal boosters, %ATK effects).</summary>
    public void RememberStats(long characterId, CharacterStats stats) => _state.RememberStats(characterId, stats);

    public CharacterStats? LastStats(long characterId) => _state.LastStats(characterId);

    // ---- crowd control (SKILL_ATTACK CrowdControlType 2/4/6)

    public void Disable(AoiKey key, TimeSpan time, int type = 0) => _state.Disable(key, time, type);

    /// <summary>The crowd control type holding the entity now (0 = none).</summary>
    public int ControlOf(AoiKey key) => _state.ControlOf(key);

    public bool IsDisabled(AoiKey key) => _state.IsDisabled(key);

    // ================================================================ wire views

    public static _buff_info View(ActiveBuff buff, DateTime now) => BuffViewRegistry.View(buff, now);

    public IReadOnlyList<_buff_info> Views(AoiKey key) => _views.Views(key);

    public _packet_s_buff_list ListPacket(AoiKey key) => _views.ListPacket(key);

    // ================================================================ attach / detach / damage

    /// <summary>
    /// Attach a buff. <paramref name="zoneUid"/> is needed for monsters (their zone); players are found in the world.
    /// Returns the outcome (<see cref="BuffAttachOutcome"/>) and the active buff.
    /// </summary>
    public Task<BuffAttachResult> AttachAsync(
        AoiKey target,
        int buffId,
        int level = 1,
        BuffCaster? caster = null,
        long zoneUid = 0,
        bool roll = true)
    {
        return _attach.AttachAsync(target, buffId, level, caster, zoneUid, roll);
    }

    /// <summary>Attach a buff to a monster (its zone is taken from the entity).</summary>
    public Task<BuffAttachResult> AttachAsync(
        MonsterEntity monster,
        int buffId,
        int level = 1,
        BuffCaster? caster = null)
    {
        return _attach.AttachAsync(Monster(monster.Uid), buffId, level, caster, monster.ZoneUid);
    }

    /// <summary>Remove a buff (GAME_CLIENT_DETACH_BUFF). Returns false when it was not active.</summary>
    public Task<bool> DetachAsync(AoiKey key, int buffId) => _detach.DetachAsync(key, buffId);

    /// <summary>Incoming damage through the victim's states (see <see cref="BuffAbsorbRegistry.AbsorbDamage"/>).</summary>
    public long AbsorbDamage(AoiKey victim, long damage, int currentHp, out long reflected)
    {
        return _absorb.AbsorbDamage(victim, damage, currentHp, out reflected);
    }

    /// <summary>The same for a player (see <see cref="BuffAbsorbRegistry.AbsorbPlayerDamage"/>).</summary>
    public long AbsorbPlayerDamage(AoiKey victim, long damage, int currentHp, out long reflected, out bool keepsOneHp)
    {
        return _absorb.AbsorbPlayerDamage(victim, damage, currentHp, out reflected, out keepsOneHp);
    }

    // ================================================================ lifecycle hooks

    /// <summary>
    /// WorldService.EnterAsync hook: reload on login / stage-out removal on warp, then GAME_CLIENT_BUFF_LIST.
    /// </summary>
    public Task OnPlayerEnteredAsync(PlayerEntity player, Zone zone) => _sessions.OnPlayerEnteredAsync(player, zone);

    /// <summary>WorldService.LeaveAsync hook: save the logout-surviving buffs.</summary>
    public Task OnPlayerLeftAsync(PlayerEntity player) => _sessions.OnPlayerLeftAsync(player);

    /// <summary>Death: remove every buff without KeepType_Die (players and monsters).</summary>
    public Task OnDiedAsync(AoiKey key) => _detach.OnDiedAsync(key);

    /// <summary>A monster left the simulation (despawn / instance destroyed).</summary>
    public void ForgetMonster(ulong monsterUid) => _detach.ForgetMonster(monsterUid);

    /// <summary>Write a character's logout-surviving buffs (replaces its rows).</summary>
    public Task PersistAsync(long characterId) => _persistence.PersistAsync(characterId);
}
