namespace Mistgate.Domain.GuildWars;

/// <summary>
/// Outcome of one guild war battle (tournament match, sabuk round field, siege, plunder, strong point, dark altar).
/// Feeds the
/// brackets (tournament win rounds / history), the sabuk round boards and makes settlement idempotent (one row per
/// battle).
/// </summary>
public sealed class GuildWarResult
{
    public long Id { get; set; }

    /// <summary>Game.GuildWars.GuildWarKind.</summary>
    public int Kind { get; set; }

    public int SiteId { get; set; }

    /// <summary>Cycle start (unix seconds) of the schedule the battle belonged to.</summary>
    public long Cycle { get; set; }

    public int Round { get; set; }

    /// <summary>Tournament match index / sabuk round tid (GUILD_WAR_SABUK_ROUND.SabukRoundId) / 0.</summary>
    public int Slot { get; set; }

    public int WorldId { get; set; }
    public long WinnerGuildId { get; set; }

    /// <summary>Camp the winner fought in (1 defense, 2 offense; 0 for wars without camps).</summary>
    public int WinnerCamp { get; set; }

    public long LoserGuildId { get; set; }
    public long WinnerScore { get; set; }
    public long LoserScore { get; set; }
    public long MvpCharacterId { get; set; }
    public string MvpName { get; set; } = "";

    /// <summary>Ended by the tournament "called game" rule (score / score gap reached early).</summary>
    public bool CalledGame { get; set; }

    /// <summary>The war's main objective was destroyed (dark altar: the altar regenerates from then on).</summary>
    public bool ObjectiveDestroyed { get; set; }

    /// <summary>Siege: the attacker's winning auction bid (its stake, spent on the siege).</summary>
    public long OffenseBid { get; set; }

    public DateTime EndedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Final scores of everyone who fought in the battle (result screens after the battlefield closed).</summary>
    public List<GuildWarResultFighter> Fighters { get; set; } = [];
}
