namespace Mistgate.Game.PlayerKill;

/// <summary>Saved aggressor marks (character, end) and the aggressions behind them (attacker, victim, end).</summary>
public sealed record PkAggressorSnapshot(
    List<(long CharacterId, DateTime Until)> Marks,
    List<(long Attacker, long Victim, DateTime Until)> Aggressions);
