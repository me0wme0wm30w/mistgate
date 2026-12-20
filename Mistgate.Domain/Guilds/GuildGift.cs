namespace Mistgate.Domain.Guilds;

/// <summary>A guild gift box in one member's gift list (GUILD_GIFT).</summary>
public sealed class GuildGift
{
    public long Id { get; set; }
    public long GuildId { get; set; }
    public long CharacterId { get; set; }
    public int GiftId { get; set; }
    public int TabType { get; set; }
    public long SenderId { get; set; }
    public string SenderName { get; set; } = "";
    public bool IsOpen { get; set; }
    public int GainType { get; set; }
    public int GainSubType { get; set; }
    public int GainValue { get; set; }
    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;
    public DateTime EndAt { get; set; } = DateTime.UtcNow.AddDays(1);
}
