using Mistgate.Protocol;

namespace Mistgate.Game.PlayerKill;

/// <summary>Result of a bounty registration.</summary>
public sealed record PlayerKillWantedResult(int Error, string Nickname, bool New, List<_cost_info> Costs);
