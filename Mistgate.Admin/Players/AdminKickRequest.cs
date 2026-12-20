namespace Mistgate.Admin.Players;

/// <summary>Disconnect a character; the reason is kept in the audit log.</summary>
public sealed record AdminKickRequest(string? Reason);
