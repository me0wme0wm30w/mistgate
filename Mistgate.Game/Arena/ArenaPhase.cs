namespace Mistgate.Game.Arena;

/// <summary>Where an Arena match is: a round's wait, a round's fight, or the closing countdown after the match.</summary>
public enum ArenaPhase
{
    Waiting = 1,
    Fighting = 2,
    Closing = 3,
}
