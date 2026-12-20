using System.Collections.Concurrent;
using Mistgate.Game.Skills;

namespace Mistgate.Game.Combat;

/// <summary>
/// Transient combat flags per character: invincibility windows, in-flight attacks, the open cast, non-target guild lists.
/// Restart: transient; combat flags and skill cooldowns start fresh, as after a relog.
/// </summary>
public sealed class CombatStateRegistry
{
    /// <summary>Latency tolerance on skill cooldowns.</summary>
    private static readonly TimeSpan CooldownTolerance = TimeSpan.FromMilliseconds(500);

    private readonly ConcurrentDictionary<long, bool> _invincible = new();
    private readonly ConcurrentDictionary<long, ConcurrentDictionary<int, DateTime>> _attacks = new();
    private readonly ConcurrentDictionary<long, ulong[]> _nonTargetGuilds = new();
    private readonly ConcurrentDictionary<(long CharacterId, int SkillId), DateTime> _cooldowns = new();
    private readonly ConcurrentDictionary<long, OpenCast> _casts = new();

    public void SetInvincible(long characterId, bool on)
    {
        if (on)
        {
            _invincible[characterId] = true;
        }
        else
        {
            _invincible.TryRemove(characterId, out _);
        }
    }

    public bool IsInvincible(long characterId) => _invincible.ContainsKey(characterId);

    public void BeginAttack(long characterId, int attackId) =>
        _attacks.GetOrAdd(characterId, _ => new())[attackId] = DateTime.UtcNow;

    /// <summary>Returns true when the attack was in flight.</summary>
    public bool CancelAttack(long characterId, int attackId) =>
        _attacks.TryGetValue(characterId, out var attacks) && attacks.TryRemove(attackId, out _);

    /// <summary>The cast the character is playing, if any (<see cref="SkillCastService"/>).</summary>
    public OpenCast? Cast(long characterId) => _casts.GetValueOrDefault(characterId);

    public void SetCast(long characterId, OpenCast cast) => _casts[characterId] = cast;

    public void SetNonTargetGuilds(long characterId, IEnumerable<ulong> guilds) =>
        _nonTargetGuilds[characterId] = guilds.ToArray();

    public IReadOnlyList<ulong> NonTargetGuilds(long characterId) =>
        _nonTargetGuilds.GetValueOrDefault(characterId) ?? [];

    /// <summary>Starts a cooldown; returns false when the skill is still cooling down (small tolerance for latency).</summary>
    public bool TryUse(long characterId, int skillId, TimeSpan cooldown)
    {
        var now = DateTime.UtcNow;
        var key = (characterId, skillId);

        if (_cooldowns.TryGetValue(key, out var until) && until - now > CooldownTolerance)
        {
            return false;
        }

        _cooldowns[key] = now + cooldown;

        return true;
    }

    /// <summary>True while a skill's cooldown runs (same latency tolerance as <see cref="TryUse"/>).</summary>
    public bool IsCooling(long characterId, int skillId) =>
        _cooldowns.TryGetValue((characterId, skillId), out var until) && until - DateTime.UtcNow > CooldownTolerance;

    /// <summary>A character left the game: its open cast ends. Cooldowns stay, so logging out cannot reset them.</summary>
    public void EndCast(long characterId) => _casts.TryRemove(characterId, out _);

    public void Forget(long characterId)
    {
        _invincible.TryRemove(characterId, out _);
        _attacks.TryRemove(characterId, out _);
        _nonTargetGuilds.TryRemove(characterId, out _);
        _casts.TryRemove(characterId, out _);

        var cooldowns = _cooldowns.Keys.Where(key => key.CharacterId == characterId).ToList();
        foreach (var key in cooldowns)
        {
            _cooldowns.TryRemove(key, out _);
        }
    }
}
