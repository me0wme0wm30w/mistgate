namespace Mistgate.Domain.Dominions;

/// <summary>
/// Persistent state of a dominion / war site (GUILD_DOMINION, siege, strong point, sanctum, altar, plunder).
/// </summary>
public sealed class Dominion
{
    /// <summary>Table id (GUILD_DOMINION.DominionId, siege tid, strong point tid ...).</summary>
    public int Id { get; set; }

    public long OwnerGuildId { get; set; }
    public DateTime? OccupiedAt { get; set; }
    public int TaxRate { get; set; }
    public int TaxRateNew { get; set; }
    public int TaxRateGold { get; set; }
    public int TaxRateNewGold { get; set; }
    public DateTime? TaxRateUpdatedAt { get; set; }
    public int ImperialOrder { get; set; }
    public DateTime? ImperialOrderEndAt { get; set; }
    public int ImperialOrderCount { get; set; }
    public int CaptureMapColorId { get; set; }
    public string Proclamation { get; set; } = "";

    /// <summary>
    /// Last dominion-wide mail of the ruling clan master (CLIENT_GAME_DOMINION_MAIL_SEND, reply
    /// last_dominion_mail_send_time).
    /// </summary>
    public DateTime? LastMailSentAt { get; set; }
}
