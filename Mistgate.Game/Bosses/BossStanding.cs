namespace Mistgate.Game.Bosses;

/// <summary>The contribution ranking of one boss fight, best rank first.</summary>
public sealed record BossStanding(int BossId, IReadOnlyList<BossContributionUnit> Units)
{
    public static BossStanding Empty(int bossId) => new(bossId, []);

    /// <summary>Damage dealt to the boss by everyone.</summary>
    public long TotalDamage => Units.Sum(unit => unit.Damage);

    public BossContributionUnit? UnitOf(long characterId) => Units.FirstOrDefault(unit => unit.Contains(characterId));
}
