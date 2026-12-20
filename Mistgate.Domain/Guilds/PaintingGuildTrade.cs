namespace Mistgate.Domain.Guilds;

/// <summary>Guild painting trade (user event): a member offers items and asks for other items in exchange.</summary>
public sealed class PaintingGuildTrade
{
    public long Id { get; set; }
    public long GuildId { get; set; }
    public int UserEventId { get; set; }
    public long OwnerCharacterId { get; set; }
    public int RegItemId { get; set; }
    public int RegItemCount { get; set; }
    public int ExchangeItemId { get; set; }
    public int ExchangeItemCount { get; set; }

    /// <summary>Another member delivered the exchange items; the owner still has to collect them.</summary>
    public bool Exchanged { get; set; }

    public long ExchangerCharacterId { get; set; }
    public bool Complete { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
