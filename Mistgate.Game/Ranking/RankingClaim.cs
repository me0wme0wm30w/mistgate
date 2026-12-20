using Mistgate.Game.Rewards;

namespace Mistgate.Game.Ranking;

/// <summary>Result of a ranking reward claim.</summary>
public sealed record RankingClaim(int Error, RewardBag Bag);
