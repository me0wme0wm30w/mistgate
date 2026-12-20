namespace Mistgate.Domain.Dominions;

/// <summary>Dominion history entry (_dominion_history_info) or storage history.</summary>
public sealed class DominionHistory
{
    public long Id { get; set; }
    public int DominionId { get; set; }
    public long GuildId { get; set; }
    public int HistoryType { get; set; }
    public int TaxRate { get; set; }
    public int PrizeTid { get; set; }
    public int TitleTid { get; set; }
    public int WantedTid { get; set; }
    public int ImperialOrderTid { get; set; }
    public long SenderId { get; set; }
    public string SenderName { get; set; } = "";
    public long ReceiverId { get; set; }
    public string ReceiverName { get; set; } = "";
    public int CostType { get; set; }
    public long CostValue { get; set; }

    /// <summary>True for storage history (GAME_CLIENT_DOMINION_STORAGE_HISTORY).</summary>
    public bool IsStorage { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
