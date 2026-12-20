using Mistgate.Protocol;

namespace Mistgate.Game.Dominions;

/// <summary>
/// Dominion mail outcome: result code, the dominion's last send time (unix s) and the paid balance (null when nothing
/// was paid).
/// </summary>
public sealed record DominionMailOutcome(int Result, ulong LastSendTime, _cost_info? Balance);
