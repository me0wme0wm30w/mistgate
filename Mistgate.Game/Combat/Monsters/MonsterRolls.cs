
namespace Mistgate.Game.Combat.Monsters;

/// <summary>Random rolls of the MONSTER table ranges (attack bursts, delays).</summary>
public static class MonsterRolls
{
    /// <summary>Normal attacks before the next skill: NormalAttackCntMin..Max.</summary>
    public static int NormalBurst(MonsterTemplate template)
    {
        var max = Math.Max(template.NormalAttackCountMin, template.NormalAttackCountMax);

        return Random.Shared.Next(template.NormalAttackCountMin, max + 1);
    }

    public static double Between(float min, float max) => min + Random.Shared.NextDouble() * Math.Max(0, max - min);
}
