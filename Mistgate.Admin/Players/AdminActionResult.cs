namespace Mistgate.Admin.Players;

/// <summary>What a player action did, in words for the operator (e.g. "kicked", "not online").</summary>
public sealed record AdminActionResult(string Outcome, long? Id = null);
