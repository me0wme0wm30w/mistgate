using System.Collections.Concurrent;
using Mistgate.GameData;

namespace Mistgate.Game.Combat;

/// <summary>
/// HP of the client-side phasing monsters (solo story instances) per character, so CLIENT_GAME_ATTACK_IN_PHASING can be
/// answered with real remaining HP. Monsters start at MONSTER_PHASING.MaxHP and are forgotten when they die.
/// Restart: transient; phasing monsters start at full health, as when the story instance is entered again.
/// </summary>
public sealed class PhasingRegistry(GameTables data)
{
    private readonly ConcurrentDictionary<(long Character, int Type, ulong Target), int> _hp = new();

    private const int DefaultMaxHp = 1000;
    private const int DefaultAttack = 50;

    public int MaxHp(int monsterId) =>
        MonsterRow(monsterId)?.Int("MaxHP") is > 0 and var hp ? hp : DefaultMaxHp;

    public int Attack(int monsterId) =>
        MonsterRow(monsterId)?.Int("PhysicalAttack") is > 0 and var attack ? attack : DefaultAttack;

    /// <summary>Apply damage and return the remaining HP (entry removed at 0).</summary>
    public int Damage(long characterId, int targetType, ulong targetId, int monsterId, int damage)
    {
        var key = (characterId, targetType, targetId);
        var hp = _hp.AddOrUpdate(
            key,
            _ => Math.Max(0, MaxHp(monsterId) - damage),
            (_, current) => Math.Max(0, current - damage));

        if (hp <= 0)
        {
            _hp.TryRemove(key, out _);
        }

        return hp;
    }

    public void Clear(long characterId)
    {
        var keys = _hp.Keys.Where(key => key.Character == characterId).ToList();
        foreach (var key in keys)
        {
            _hp.TryRemove(key, out _);
        }
    }

    private CsvRow? MonsterRow(int monsterId) =>
        data.Table("MONSTER_PHASING").Find("MonsterId", monsterId) ?? data.Table("MONSTER").Find("MonsterId", monsterId);
}
