namespace Mistgate.Domain.PlayerKill;

/// <summary>Experience lost on death that can be recovered (death_penalty_info).</summary>
public sealed class DeathPenalty
{
    public long Id { get; set; }
    public long CharacterId { get; set; }
    public int PenaltyType { get; set; }
    public int StageId { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public long Exp { get; set; }
    public int Level { get; set; }
    public bool Recovered { get; set; }

    /// <summary>When and how the experience was recovered (recovery_type 0 free, 1 general, 2 advanced, 3 item).</summary>
    public DateTime? RecoveredAt { get; set; }

    public int RecoveryType { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
