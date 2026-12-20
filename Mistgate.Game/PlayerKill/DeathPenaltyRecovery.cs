using Mistgate.Protocol;

namespace Mistgate.Game.PlayerKill;

/// <summary>Result of a death penalty experience recovery.</summary>
public sealed record DeathPenaltyRecovery(
    int Error,
    long AddExp,
    List<_used_cost_info> Costs,
    List<_stack_item_info> Deleted);
