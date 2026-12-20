using Mistgate.Game.GuildWars;

namespace Mistgate.Admin.WorldEvents;

/// <summary>
/// A guild war site now: its phase and round, the phase window and the round's battle window (UTC), and whether an
/// operator override runs it, the site is sealed or the cycle is called off.
/// </summary>
public sealed record AdminWarSiteView(
    GuildWarKind Kind,
    int SiteId,
    GuildWarPhase Phase,
    int Round,
    DateTime PhaseStart,
    DateTime PhaseEnd,
    DateTime? BattleStart,
    DateTime? BattleEnd,
    bool Forced,
    bool Sealed,
    bool Cancelled);
