namespace Mistgate.Domain.Progress;

/// <summary>A play statistic counter (PLAYDATA.PlayDataId); achievements are evaluated against these.</summary>
public sealed class CharacterPlayData
{
    public long CharacterId { get; set; }
    public int PlayDataId { get; set; }
    public long Count { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
