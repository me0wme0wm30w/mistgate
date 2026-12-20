namespace Mistgate.Admin.Players;

/// <summary>A currency attachment: cost sub type and amount.</summary>
public sealed record AdminMailCurrency(int CostSubType, long Amount);
