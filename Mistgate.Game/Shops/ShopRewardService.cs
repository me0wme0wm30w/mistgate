using Mistgate.Game.Rewards;

namespace Mistgate.Game.Shops;

/// <summary>
/// The reward / cost API of every shop purchase (NPC, UI, dungeon, guild, daily-round, period-goods and exchange shops).
/// Creating it switches this request's bag-full overflow to the shop delivery mail instead of the generic one, so a shop
/// service that takes this instead of <see cref="RewardService"/> cannot forget it (the quality gate rejects shop services
/// that depend on <see cref="RewardService"/> directly).
/// </summary>
public sealed class ShopRewardService
{
    /// <summary>SYSTEM_DATA column of the mail preset every shop purchase overflows into when the bag is full.</summary>
    public const string OverflowMailColumn = "Mail_SHOP_Inven_Full_System";

    private readonly RewardService rewards;

    public ShopRewardService(RewardService rewards)
    {
        this.rewards = rewards;
        rewards.UseOverflowPreset(OverflowMailColumn);
    }

    public Task<int> LevelAsync(long characterId) => rewards.LevelAsync(characterId);

    public Task GrantAsync(long characterId, long id, long count, RewardBag bag, int rewardType = 0)
    {
        return rewards.GrantAsync(characterId, id, count, bag, rewardType);
    }

    public Task<bool> GrantPackageAsync(long characterId, long packageId, int times, RewardBag bag)
    {
        return rewards.GrantPackageAsync(characterId, packageId, times, bag);
    }

    public Task<bool> SpendAsync(long characterId, long id, long amount, RewardBag bag)
    {
        return rewards.SpendAsync(characterId, id, amount, bag);
    }

    public Task SaveAsync() => rewards.SaveAsync();
}
