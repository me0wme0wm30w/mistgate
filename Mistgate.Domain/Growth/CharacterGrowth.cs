namespace Mistgate.Domain.Growth;

/// <summary>
/// A per-character progression counter (mastery level, potential level, holy stuff grade, pet grade, active deck...).
/// One row per (character, kind, key); the meaning of Level/Exp/Grade is documented on <see cref="GrowthKind"/>.
/// </summary>
public sealed class CharacterGrowth
{
    public long CharacterId { get; set; }
    public GrowthKind Kind { get; set; }
    public long Key { get; set; }

    public int Level { get; set; }
    public long Exp { get; set; }
    public int Grade { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
