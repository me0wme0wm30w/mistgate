namespace Mistgate.Game.PlayerKill;

/// <summary>
/// How a hit on a player counts: not allowed; allowed without consequence (duel, battlefield enemy, hostile guild, an
/// aggressor or chaotic target, a stage without alignment); or an aggression on an innocent player, which marks the attacker
/// as aggressor and costs alignment points on a kill.
/// </summary>
public enum PvpHitKind
{
    Denied,
    Free,
    Aggression,
}
