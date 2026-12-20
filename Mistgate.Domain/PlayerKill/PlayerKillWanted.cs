namespace Mistgate.Domain.PlayerKill;

/// <summary>A bounty placed on a character (_pk_wanted_info).</summary>
public sealed class PlayerKillWanted
{
    public long Id { get; set; }
    public long RegistrantId { get; set; }
    public long TargetId { get; set; }
    public int PrizeType { get; set; }
    public long Prize { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime EndsAt { get; set; } = DateTime.UtcNow.AddDays(7);
}
