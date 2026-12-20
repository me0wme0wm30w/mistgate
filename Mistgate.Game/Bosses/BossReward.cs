using Mistgate.Game.Rewards;
using Mistgate.Protocol;

namespace Mistgate.Game.Bosses;

/// <summary>What one contributor received from a boss kill, kept for the result lists after the kill.</summary>
public sealed record BossReward(
    IReadOnlyList<_cost_info> Costs,
    IReadOnlyList<_character_inven_item> Items,
    IReadOnlyList<_simple_item_info> SimpleItems)
{
    public static BossReward From(RewardBag bag) => new(
        bag.CostInfos.Select(cost => cost.Clone()).ToList(),
        bag.ItemViews.ToList(),
        bag.Granted.Concat(bag.Mailed).Select(item => item.Clone()).ToList());
}
