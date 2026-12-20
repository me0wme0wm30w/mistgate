namespace Mistgate.Admin.Players;

/// <summary>Mute a character's chat for <see cref="Minutes"/>.</summary>
public sealed record AdminMuteRequest(int Minutes, string? Reason);
