namespace Mistgate.Domain.PlayerKill;

/// <summary>One PvP kill/death event from the point of view of the character (_pk_history_info).</summary>
public sealed class PlayerKillHistory
{
    public long Id { get; set; }
    public long CharacterId { get; set; }
    public long OpponentId { get; set; }
    public string OpponentName { get; set; } = "";
    public int OpponentClass { get; set; }
    public int OpponentCombatPoint { get; set; }

    /// <summary>true = the character won (killed the opponent).</summary>
    public bool Won { get; set; }

    public bool IsAggressor { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
}
