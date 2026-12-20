using Mistgate.Domain.Characters;
using Mistgate.Game.Rewards;

namespace Mistgate.Game.Instances;

/// <summary>
/// A character that paid its way into an instance dungeon, with what it spent (pushed to it once it is inside).
/// </summary>
public sealed record InstanceEntrant(Character Character, RewardBag Spent);
