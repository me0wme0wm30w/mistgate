namespace Mistgate.Admin.Players;

/// <summary>One currency balance (cost sub type, as the mail and reward APIs use).</summary>
public sealed record AdminCurrencyLine(int CostSubType, long Amount);
