using System.Collections.Concurrent;
using Mistgate.Game.Combat;
using Mistgate.Game.Stats;
using Mistgate.Game.World;

namespace Mistgate.Game.Buffs;

/// <summary>
/// In-memory buff state of every entity (players by character id, monsters by entity uid): the buff holders, crowd-control
/// windows, the last computed stats of online characters and the "stats / saved buffs changed" marks the tick loop works off.
/// Read-only queries over the active buffs live here too (40xx states, STATUS modifiers).
/// Restart: checkpoint; logout-surviving player buffs are in character_buff (saved by the buff loop and on leave);
/// other buffs end as on a logout.
/// </summary>
public sealed class BuffStateRegistry
{
    private readonly ConcurrentDictionary<AoiKey, BuffHolder> _holders = new();
    private readonly ConcurrentDictionary<long, byte> _statsDirty = new();
    private readonly ConcurrentDictionary<long, byte> _persistDirty = new();
    private readonly ConcurrentDictionary<long, CharacterStats> _lastStats = new();
    private readonly ConcurrentDictionary<AoiKey, DateTime> _disabledUntil = new();
    private readonly ConcurrentDictionary<AoiKey, (int Type, DateTime Until)> _control = new();

    // ================================================================ holders

    public BuffHolder Holder(AoiKey key) => _holders.GetOrAdd(key, _ => new BuffHolder());

    public bool TryGet(AoiKey key, out BuffHolder holder) => _holders.TryGetValue(key, out holder!);

    public void Remove(AoiKey key) => _holders.TryRemove(key, out _);

    /// <summary>
    /// Remove the holder only while it is still <paramref name="holder"/> (a newer login may have replaced it).
    /// </summary>
    public void Remove(AoiKey key, BuffHolder holder)
    {
        _holders.TryRemove(new KeyValuePair<AoiKey, BuffHolder>(key, holder));
    }

    public KeyValuePair<AoiKey, BuffHolder>[] Snapshot() => _holders.ToArray();

    // ================================================================ queries

    public IReadOnlyList<ActiveBuff> List(AoiKey key)
    {
        if (!_holders.TryGetValue(key, out var holder))
        {
            return [];
        }

        lock (holder)
        {
            return holder.Buffs.Values.ToList();
        }
    }

    public bool Has(AoiKey key, int buffId)
    {
        if (!_holders.TryGetValue(key, out var holder))
        {
            return false;
        }

        lock (holder)
        {
            return holder.Buffs.ContainsKey(buffId);
        }
    }

    /// <summary>True when any active buff of the entity carries one of the 40xx states.</summary>
    public bool HasState(AoiKey key, params int[] states)
    {
        if (!_holders.TryGetValue(key, out var holder))
        {
            return false;
        }

        lock (holder)
        {
            return holder.Buffs.Values.Any(buff =>
                buff.Def.Effects.Any(effect => IsState(effect) && states.Contains(effect.Index)));
        }
    }

    /// <summary>Sum of the values of a 40xx state over the active buffs.</summary>
    public long StateValue(AoiKey key, int state)
    {
        if (!_holders.TryGetValue(key, out var holder))
        {
            return 0;
        }

        lock (holder)
        {
            return holder.Buffs.Values.Sum(buff => buff.Def.Effects
                .Where(effect => IsState(effect) && effect.Index == state)
                .Sum(buff.ValueOf));
        }
    }

    /// <summary>STATUS modifiers of an entity's buffs (monsters: applied by DamageFormula).</summary>
    public IReadOnlyDictionary<int, long> StatsOf(AoiKey key)
    {
        var accumulator = new StatAccumulator();
        Collect(key, accumulator);

        return accumulator.Raw;
    }

    /// <summary>
    /// STATUS effects (x stacks) and the passives (BUFF.PassiveID) of the active buffs into <paramref name="accumulator"/>.
    /// </summary>
    public void Collect(AoiKey key, StatAccumulator accumulator)
    {
        if (!_holders.TryGetValue(key, out var holder))
        {
            return;
        }

        lock (holder)
        {
            foreach (var buff in holder.Buffs.Values)
            {
                foreach (var effect in buff.Def.Effects.Where(effect => effect.Type == BuffIndexType.Status))
                {
                    accumulator.Add(effect.Index, buff.ValueOf(effect));
                }

                foreach (var passiveId in buff.Def.PassiveIds)
                {
                    accumulator.AddPassive(passiveId, buff.Level);
                }
            }
        }
    }

    private static bool IsState(BuffEffect effect) => effect.Type is BuffIndexType.State or BuffIndexType.StateEx;

    // ================================================================ last computed stats

    public void RememberStats(long characterId, CharacterStats stats) => _lastStats[characterId] = stats;

    public CharacterStats? LastStats(long characterId) => _lastStats.GetValueOrDefault(characterId);

    public void ForgetStats(long characterId) => _lastStats.TryRemove(characterId, out _);

    // ================================================================ crowd control (SKILL_ATTACK CrowdControlType 2/4/6)

    /// <summary>Take the entity out of action for <paramref name="time"/>, held by crowd control <paramref name="type"/> (0 = unnamed).</summary>
    public void Disable(AoiKey key, TimeSpan time, int type = 0)
    {
        var until = DateTime.UtcNow + time;
        _disabledUntil.AddOrUpdate(key, until, (_, old) => old > until ? old : until);
        MarkControl(key, type, time);
    }

    /// <summary>Record that crowd control <paramref name="type"/> holds the entity for <paramref name="time"/> (terrify too).</summary>
    public void MarkControl(AoiKey key, int type, TimeSpan time)
    {
        if (type > 0)
        {
            _control[key] = (type, DateTime.UtcNow + time);
        }
    }

    /// <summary>The crowd control type holding the entity now (0 = none).</summary>
    public int ControlOf(AoiKey key) =>
        _control.TryGetValue(key, out var control) && control.Until > DateTime.UtcNow ? control.Type : 0;

    public bool IsDisabled(AoiKey key) => _disabledUntil.TryGetValue(key, out var until) && until > DateTime.UtcNow;

    public void ClearDisable(AoiKey key)
    {
        _disabledUntil.TryRemove(key, out _);
        _control.TryRemove(key, out _);
    }

    /// <summary>Drop the crowd-control windows that ran out.</summary>
    public void PruneDisabled()
    {
        foreach (var (key, _) in _disabledUntil.ToArray())
        {
            if (!IsDisabled(key))
            {
                _disabledUntil.TryRemove(key, out _);
            }
        }

        foreach (var (key, _) in _control.ToArray())
        {
            if (ControlOf(key) == 0)
            {
                _control.TryRemove(key, out _);
            }
        }
    }

    // ================================================================ change marks (worked off by BuffTickRegistry)

    public void MarkStatsDirty(long characterId) => _statsDirty[characterId] = 0;

    public void MarkPersistDirty(long characterId) => _persistDirty[characterId] = 0;

    /// <summary>A player's buff went away: its stats and / or saved buffs need a refresh.</summary>
    public void MarkChanged(AoiKey key, ActiveBuff gone)
    {
        if (key.EntityType != EntityTypes.User)
        {
            return;
        }

        if (gone.Def.HasStats)
        {
            _statsDirty[(long)key.Uid] = 0;
        }

        if (gone.Def.KeepOnLogout)
        {
            _persistDirty[(long)key.Uid] = 0;
        }
    }

    public List<long> StatsDirty() => _statsDirty.Keys.ToList();

    public void ClearStatsDirty(long characterId) => _statsDirty.TryRemove(characterId, out _);

    public List<long> PersistDirty() => _persistDirty.Keys.ToList();

    public void ClearPersistDirty(long characterId) => _persistDirty.TryRemove(characterId, out _);
}
