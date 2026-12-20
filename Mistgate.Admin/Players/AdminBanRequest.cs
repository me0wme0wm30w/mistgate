namespace Mistgate.Admin.Players;

/// <summary>Ban an account for <see cref="Minutes"/> (null = until lifted) with a reason kept for the operators.</summary>
public sealed record AdminBanRequest(int? Minutes, string? Reason);
