using Mistgate.Game.Stats;

namespace Mistgate.Game.Combat.Pvp;

/// <summary>
/// A player's hit on a player once applied: the damage taken, the damage going back to the attacker, whether it decided a
/// duel (the loser kept at 1 HP), whether it is the blow that killed the victim and the victim's defensive passives that
/// fired.
/// </summary>
public sealed record PvpHitOutcome(
    long Dealt,
    long Reflected,
    bool DuelDecided,
    bool Killed,
    IReadOnlyList<ConditionalPassive> VictimProcs);
