namespace Mistgate.Domain.Guilds;

/// <summary>Guild history log entry (GUILD_HISTORY.HistoryId + parameters).</summary>
public sealed class GuildHistory
{
    public long Id { get; set; }
    public long GuildId { get; set; }
    public int HistoryIndex { get; set; }
    public int HistoryGroup { get; set; }
    public int HistorySubGroup { get; set; }
    public long MemberId { get; set; }
    public string Text { get; set; } = "";
    public long Num { get; set; }
    public int CostType { get; set; }
    public long CostValue { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
