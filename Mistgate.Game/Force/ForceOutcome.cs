using Mistgate.Domain.Force;
using Mistgate.Protocol;

namespace Mistgate.Game.Force;

/// <summary>Result of a force learn / upgrade / apply.</summary>
public sealed record ForceOutcome(
    int Error,
    CharacterForce? Force,
    List<_stack_item_info> Deleted,
    List<_cost_info> Costs);
