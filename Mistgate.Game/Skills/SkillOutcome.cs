using Mistgate.Protocol;

namespace Mistgate.Game.Skills;

/// <summary>Result of a skill learn / level-up: error code (0 = ok), consumed stacks, new balances.</summary>
public sealed record SkillOutcome(int Error, List<_stack_item_info> Deleted, List<_cost_info> Costs);
