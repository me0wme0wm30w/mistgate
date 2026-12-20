namespace Mistgate.Game.GuildWars;

/// <summary>
/// One stretch of a war site's timeline: phase <paramref name="Phase"/> of round <paramref name="Round"/> (0 = no round) between
/// <paramref name="Start"/> and <paramref name="End"/> (unix seconds). <paramref name="Cycle"/> is the cycle's start (unix seconds),
/// the key results are stored under; <paramref name="BattleStart"/>/<paramref name="BattleEnd"/> are the round's fighting window.
/// </summary>
public sealed record GuildWarSegment(
    GuildWarKind Kind,
    int SiteId,
    int Round,
    GuildWarPhase Phase,
    long Start,
    long End,
    long Cycle,
    long BattleStart,
    long BattleEnd)
{
    /// <summary>Opened by an operator (GM command / ServerConfig.Developer.GuildWarForceStart) instead of the table schedule.</summary>
    public bool Forced { get; init; }

    /// <summary>
    /// The site's content is not open yet (schedule): strong point before Time_Dynamization (status 0), plunder before
    /// Contents_OpenDate (status 5), dark altar before Altar_UnsealTime (status 2 sealed).
    /// </summary>
    public bool NotOpen { get; init; }

    /// <summary>Sealed by the operator (ServerConfig.GuildWarSealedSites): strong point 1, dark altar 2, plunder 6 (maintenance); no battle opens.</summary>
    public bool Sealed { get; init; }

    /// <summary>
    /// This cycle was called off (GuildWarRegistry.Cancel): siege auction closed without an attacker (status 4), plunder stopped because
    /// the defending (King) clan changed (status 3).
    /// </summary>
    public bool Cancelled { get; init; }

    /// <summary>Cycle key the results are stored under (operator runs negated so they never collide with scheduled cycles).</summary>
    public long ResultCycle => Forced ? -Cycle : Cycle;

    public bool Contains(long now) => now >= Start && now < End;

    /// <summary>Identity of the phase (a change = a transition to run).</summary>
    public string Key => $"{Kind}:{SiteId}:{Cycle}:{Round}:{Phase}:{Forced}";

    public static GuildWarSegment Idle(GuildWarKind kind, int siteId, long now, long nextStart) =>
        new(kind, siteId, 0, GuildWarPhase.Idle, now, nextStart, 0, nextStart, nextStart);
}
