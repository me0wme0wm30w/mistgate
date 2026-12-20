namespace Mistgate.Game.CompetitiveRaids;

/// <summary>
/// Where a Competitive Raid is: the wait before the fight, the fight for the boss, the reward time after the boss fell,
/// and the closing countdown after the result.
/// </summary>
public enum CompeteRaidPhase
{
    Waiting = 1,
    Fighting = 2,
    Rewarding = 3,
    Closing = 4,
}
