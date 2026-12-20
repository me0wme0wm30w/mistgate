namespace Mistgate.Game.GuildWars.Battlefields;

/// <summary>Outcome of a war monster purchase: error, seconds left (production / cooldown) and the objective that will appear.</summary>
public sealed record GuildWarPurchase(GuildWarPurchaseError Error, int RemainSeconds, GuildWarObjective? Objective = null);
