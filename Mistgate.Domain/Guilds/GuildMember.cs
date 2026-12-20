namespace Mistgate.Domain.Guilds;

/// <summary>
/// Guild membership of a character (one guild per character). Grade 1 = master, 2 = vice master, 4 = member.
/// </summary>
public sealed class GuildMember
{
    public long CharacterId { get; set; }
    public long GuildId { get; set; }
    public int Grade { get; set; } = 4;
    public string CustomTitle { get; set; } = "";
    public int PositionNum { get; set; }
    public long PartnerMemberId { get; set; }
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Per-member authority overrides: "id:1;id:0".</summary>
    public string Authorities { get; set; } = "";

    public int CostGiveCount { get; set; }
    public DateTime? LastSupplyAt { get; set; }
}
