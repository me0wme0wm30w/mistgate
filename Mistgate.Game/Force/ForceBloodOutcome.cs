using Mistgate.Domain.Force;
using Mistgate.Protocol;

namespace Mistgate.Game.Force;

/// <summary>Result of a blood training step.</summary>
public sealed record ForceBloodOutcome(
    int Error,
    CharacterForceBlood? Blood,
    List<_stack_item_info> Deleted,
    List<_cost_info> Costs);
