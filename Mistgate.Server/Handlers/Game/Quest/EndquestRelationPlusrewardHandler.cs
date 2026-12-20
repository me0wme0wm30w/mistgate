using Mistgate.Domain.Quests;
using Mistgate.Game.Achievements;
using Mistgate.Game.Costs;
using Mistgate.Game.Quests;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Quest;

/// <summary>
/// CLIENT_GAME_ENDQUEST_RELATION_PLUSREWARD {RewardIndex}: claim an episode (relation quest group) bonus from
/// QUEST_RELATION_REWARD, once, after the episode's relation quests are finished (<see cref="RelationRewardService"/>).
/// The claim counts on the Mystery scroll play-data counters. An unknown episode is refused with WARP_NOT_DOING_QUEST.
/// </summary>
[Packet(PacketType.ClientGameEndquestRelationPlusreward)]
public sealed class EndquestRelationPlusrewardHandler(
    RewardService rewards,
    RelationRewardService episodes,
    PlayDataService playData)
    : PacketHandler<CLIENT_GAME_ENDQUEST_RELATION_PLUSREWARD>
{
    private const int RewardItemSlots = 5;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ENDQUEST_RELATION_PLUSREWARD req)
    {
        var reply = new GAME_CLIENT_ENDQUEST_RELATION_PLUSREWARD { Index = req.RewardIndex, Result = (int)PacketError.WarpNotDoingQuest };
        if (ctx.Session.CharacterId is not { } characterId || episodes.Episode(req.RewardIndex) is not { } row)
        {
            await ctx.SendAsync(reply);
            return;
        }

        reply.Result = await episodes.ClaimErrorAsync(characterId, row);
        if (reply.Result == 0)
        {
            var bag = new RewardBag();
            await GrantRewardsAsync(characterId, row, bag);
            await episodes.MarkClaimedAsync(characterId, row);
            await rewards.SaveAsync();
            await playData.RecordAsync(ctx, characterId, PlayDataEvents.MysteryScrollCompleted(row.Int("EpisodeType")));

            reply.State = (int)QuestState.Completed;
            reply.CurrentLevel = await rewards.LevelAsync(characterId);
            reply.CostInfos.AddRange(bag.CostInfos);
            reply.RewardItem.AddRange(bag.ItemViews);
        }

        await ctx.SendAsync(reply);
    }

    private async Task GrantRewardsAsync(long characterId, CsvRow row, RewardBag bag)
    {
        var classId = await rewards.ClassIdAsync(characterId);

        var gold = row.Long("RewardGOLD");
        if (gold > 0)
        {
            await rewards.GrantAsync(characterId, MoneyId.Copper, gold, bag, RewardService.TypeMoney);
        }

        var goodsType = row.Long("RewardGoodsType");
        var goodsCount = row.Long("RewardGoodsCount");
        if (goodsType > 0 && goodsCount > 0)
        {
            await rewards.GrantAsync(characterId, goodsType, goodsCount, bag, RewardService.TypeMoney);
        }

        for (var slot = 1; slot <= RewardItemSlots; slot++)
        {
            var itemId = PerClass(RewardService.Longs(row, $"RewardItemId0{slot}"), classId);
            if (itemId > 0)
            {
                var count = Math.Max(1, row.Long($"RewardItemCount0{slot}"));
                await rewards.GrantAsync(characterId, itemId, count, bag, RewardService.TypeItem);
            }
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
