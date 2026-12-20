namespace Mistgate.Game.Items.Sublimation;

/// <summary>
/// One possible reward of an Altar of Sublimation reward group (an ITEM_LOFTY_REWARD row): the item (by use id) and
/// count, its normal weight, and the weight it gains for each registered material that matches it
/// (ITEM_LOFTY_MATCHING).
/// </summary>
public sealed record SublimationReward(int UseId, int Count, long Weight, long MatchBonus);
