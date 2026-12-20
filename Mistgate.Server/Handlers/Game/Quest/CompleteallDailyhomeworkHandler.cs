using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Quests;
using Mistgate.Game.Achievements;
using Mistgate.Game.Costs;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Quest;

/// <summary>
/// CLIENT_GAME_COMPLETEALL_DAILYHOMEWORK -> GAME_CLIENT_COMPLETEALL_DAILYHOMEWORK {result, endquestindexs, costInfos,
/// rewardItems}: turn in every daily homework (QUESTDAILY_HOMEWORK) whose objective is done (state Completable, or the
/// counter reached Parameter1): each is completed and pays RewardGOLD, RewardGoods* and RewardItem01/02 (per-class id
/// vectors). Homework rows are reset daily by ResetService. Each completed homework counts on the daily task play-data
/// counters.
/// </summary>
[Packet(PacketType.ClientGameCompleteallDailyhomework)]
public sealed class CompleteallDailyhomeworkHandler(GameDbContext db, RewardService rewards, PlayDataService playData)
    : PacketHandler<CLIENT_GAME_COMPLETEALL_DAILYHOMEWORK>
{
    private const int RewardItemSlots = 2;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_COMPLETEALL_DAILYHOMEWORK req)
    {
        var reply = new GAME_CLIENT_COMPLETEALL_DAILYHOMEWORK();
        if (ctx.Session.CharacterId is not { } characterId)
        {
            reply.Result = (int)PacketError.CommonNotExistsCharacter;
            await ctx.SendAsync(reply);
            return;
        }

        var table = rewards.Table("QUESTDAILY_HOMEWORK");
        var homeworkIds = table.Rows
            .Select(row => row.Int("QuestDailyHomeworkId"))
            .Where(id => id > 0)
            .ToHashSet();

        var openHomework = await db.Quests
            .Where(quest => quest.CharacterId == characterId)
            .Where(quest => homeworkIds.Contains(quest.QuestIndex) && quest.State != QuestState.Completed)
            .ToListAsync();

        var bag = new RewardBag();
        var classId = await rewards.ClassIdAsync(characterId);

        foreach (var homework in openHomework)
        {
            var row = table.Find("QuestDailyHomeworkId", homework.QuestIndex);
            if (row is null || !IsObjectiveDone(homework, row))
            {
                continue;
            }

            homework.State = QuestState.Completed;
            homework.UpdatedAt = DateTime.UtcNow;

            await GrantRewardsAsync(characterId, row, classId, bag);
            reply.Endquestindexs.Add(homework.QuestIndex);
        }

        if (reply.Endquestindexs.Count > 0)
        {
            await rewards.SaveAsync();
            await playData.RecordAsync(ctx, characterId, PlayDataEvents.DailyTaskCompleted(), reply.Endquestindexs.Count);
        }

        reply.CostInfos.AddRange(bag.CostInfos);
        reply.RewardItems.AddRange(bag.ItemViews);
        await ctx.SendAsync(reply);
    }

    private static bool IsObjectiveDone(CharacterQuest homework, CsvRow row)
    {
        return homework.State == QuestState.Completable || homework.CurrentCount >= Math.Max(1, row.Int("Parameter1"));
    }

    private async Task GrantRewardsAsync(long characterId, CsvRow row, int classId, RewardBag bag)
    {
        await rewards.GrantAsync(characterId, MoneyId.Copper, row.Long("RewardGOLD"), bag, RewardService.TypeMoney);
        await rewards.GrantAsync(
            characterId,
            row.Long("RewardGoodsType"),
            row.Long("RewardGoodsCount"),
            bag,
            RewardService.TypeMoney);

        for (var slot = 1; slot <= RewardItemSlots; slot++)
        {
            var itemId = PerClass(RewardService.Longs(row, $"RewardItem{slot:00}Id"), classId);
            var count = row.Long($"RewardItem{slot:00}Count");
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
