namespace Mistgate.Domain.Items;

/// <summary>Which option-change flow a <see cref="PendingItemReroll"/> belongs to.</summary>
public enum RerollKind
{
    RandomOption = 1,
    StampOption = 2,
    Passive = 3,
    Hole = 4,
    MagicOrbOption = 5,
}
