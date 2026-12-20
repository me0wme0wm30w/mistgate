namespace Mistgate.Game.Items.Sublimation;

/// <summary>
/// One Altar of Sublimation recipe (an ITEM_LOFTY_MATERIAL row): the three material slots, what one attempt costs
/// (currencies and items), the rates of a great success and of a tradable reward (out of 100000), the reward group
/// (ITEM_LOFTY_REWARD) and the stages the altar can be used in (empty = anywhere).
/// </summary>
public sealed record SublimationRecipe(
    int LoftyId,
    IReadOnlyList<SublimationSlot> Slots,
    IReadOnlyList<(int Type, long Amount)> Costs,
    IReadOnlyList<(int Id, long Count)> Items,
    int GreatSuccessRate,
    int TradableRewardRate,
    int RewardGroup,
    IReadOnlyList<int> Stages);
