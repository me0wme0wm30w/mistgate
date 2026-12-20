using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Quest;

/// <summary>
/// CLIENT_GAME_REWARD_DAILYHOMEWORK_PLUSREWARD {Count}: claim the daily-homework clear-count bonus
/// (QUESTDAILY_HOMEWORK_PLUSREWARD, per-class item). A clear count without a bonus row is refused with
/// QUESTDAILY_NOT_PLUS_REWARD.
/// </summary>
[Packet(PacketType.ClientGameRewardDailyhomeworkPlusreward)]
public sealed class RewardDailyhomeworkPlusrewardHandler(RewardService rewards)
    : PacketHandler<CLIENT_GAME_REWARD_DAILYHOMEWORK_PLUSREWARD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REWARD_DAILYHOMEWORK_PLUSREWARD req)
    {
        var reply = new GAME_CLIENT_REWARD_DAILYHOMEWORK_PLUSREWARD
        {
            Count = req.Count,
            Result = (int)PacketError.QuestdailyNotPlusReward,
        };
        var row = rewards.Table("QUESTDAILY_HOMEWORK_PLUSREWARD").Find("ClearCount", req.Count);

        if (ctx.Session.CharacterId is { } characterId && row is not null)
        {
            var bag = new RewardBag();
            await GrantRewardsAsync(characterId, row, bag);
            await rewards.SaveAsync();

            reply.Result = 0;
            reply.CostInfos.AddRange(bag.CostInfos);
            reply.RewardItem.AddRange(bag.ItemViews);
        }

        await ctx.SendAsync(reply);
    }

    private async Task GrantRewardsAsync(long characterId, CsvRow row, RewardBag bag)
    {
        var classId = await rewards.ClassIdAsync(characterId);

        var goodsType = row.Long("RewardGoodsType");
        var goodsCount = row.Long("RewardGoodsCount");
        if (goodsType > 0 && goodsCount > 0)
        {
            await rewards.GrantAsync(characterId, goodsType, goodsCount, bag, RewardService.TypeMoney);
        }

        var itemId = PerClass(RewardService.Longs(row, "RewardItemId"), classId);
        if (itemId > 0)
        {
            var count = Math.Max(1, row.Long("RewardItemCount"));
            await rewards.GrantAsync(characterId, itemId, count, bag, RewardService.TypeItem);
        }
    }

    /// <summary>Per-class id vectors hold one id per class (ClassId 1..n); single values apply to everyone.</summary>
    private static long PerClass(long[] ids, int classId)
    {
        if (ids.Length == 0)
        {
            return 0;
        }

        return ids.Length == 1 ? ids[0] : ids[Math.Clamp(classId - 1, 0, ids.Length - 1)];
    }
}
