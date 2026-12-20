using Mistgate.Game.Rewards;

namespace Mistgate.Game.Achievements;

/// <summary>Result of an achievement reward claim (error 0 = granted into Bag).</summary>
public sealed record AchievementClaim(int Error, RewardBag Bag);
