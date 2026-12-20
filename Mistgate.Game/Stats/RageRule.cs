namespace Mistgate.Game.Stats;

/// <summary>
/// The dragon rage gauge of a character where it stands: its maximum and the share of it that comes back every vitals
/// tick (per 10000), table values plus the character's AddMaxRage / RatioMaxRagePerRecovery stats.
/// </summary>
public sealed record RageRule(int MaxRage, int RecoveryRatio)
{
    private const long RatioScale = 10000;

    public static readonly RageRule None = new(0, 0);

    /// <summary>Rage recovered every vitals tick.</summary>
    public int PerTick => (int)(MaxRage * (long)Math.Max(0, RecoveryRatio) / RatioScale);
}
