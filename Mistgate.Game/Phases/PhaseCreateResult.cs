using Mistgate.Protocol;

namespace Mistgate.Game.Phases;

/// <summary>Result of unlocking a class phase.</summary>
public sealed record PhaseCreateResult(int Error, List<_cost_info> Costs);
