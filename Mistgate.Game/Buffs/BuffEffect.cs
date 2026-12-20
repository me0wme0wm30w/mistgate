
namespace Mistgate.Game.Buffs;

/// <summary>
/// One BuffIndexType_n / BuffIndex_n / BuffValue_n / LevelUpBuffValue_n / BuffValueEx_n / CalculateType_n triple of a
/// BUFF row.
/// </summary>
public sealed record BuffEffect(
    BuffIndexType Type,
    int Index,
    long Value,
    long LevelUpValue,
    float ValueEx,
    int CalculateType)
{
    /// <summary>Value at a buff level (BuffValue + LevelUpBuffValue * (level - 1)).</summary>
    public long At(int level) => Value + LevelUpValue * Math.Max(0, level - 1);
}
