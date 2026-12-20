using Mistgate.Config;
using Mistgate.Game.Buffs;

namespace Mistgate.Server.Tests.Buffs;

/// <summary>Hand-made BUFF rows and a lock-free attach helper for the pure buff rule tests.</summary>
internal static class BuffTestDefs
{
    public static readonly DateTime Now = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);

    public static BuffDef Def(
        int id,
        int applyType = 0,
        int updateRule = 0,
        int maxStacks = 0,
        float time = 10,
        BuffKind kind = BuffKind.Duration,
        int armorType = 0,
        int probability = 1000,
        bool align = false,
        int[]? detach = null,
        params BuffEffect[] effects)
    {
        return new BuffDef(
            id, 1, applyType, false, updateRule, false, false, false, armorType, probability, maxStacks, 0, 0, false,
            kind, align, time, 0, effects, [], detach ?? [], false);
    }

    public static BuffEffect State(int index, long value = 0) => new(BuffIndexType.State, index, value, 0, 0, 0);

    public static BuffCaster Caster(uint attackId = 0) => new(1, 7, 100, attackId);

    /// <summary>
    /// Attach <paramref name="buffDef"/> at <paramref name="now"/> (default <see cref="Now"/>) with the plain duration.
    /// </summary>
    public static BuffAttachResult Put(
        BuffHolder holder,
        BuffDef buffDef,
        int level = 1,
        DateTime? now = null,
        uint attackId = 0,
        List<ActiveBuff>? removed = null)
    {
        var attachedAt = now ?? Now;

        return BuffAttachRules.Put(
            holder,
            buffDef,
            level,
            Caster(attackId),
            attachedAt,
            buffLevel => BuffAttachRules.EndOf(buffDef, buffLevel, attachedAt, 0, 0, BuffAlignRounding.Before),
            removed ?? []);
    }
}
