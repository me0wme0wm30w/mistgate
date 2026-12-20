using Mistgate.Domain.Content;
using Mistgate.Domain.Quests;
using Mistgate.Game.Characters;
using Mistgate.Game.Costs;
using Mistgate.Game.Quests.Requests;
using Mistgate.Game.Time;
using Mistgate.GameData.Quests;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.Quests;

/// <summary>
/// Instant completion (CLIENT_GAME_IMMEDIATELY_COMPLETE_QUEST) of a taken mission or request whose row allows it: it
/// costs the row's items ("[R] Proxy Order": "used to instantly complete a Mission or Request") and each quest type has
/// its own daily limit, counted since the server's last daily reset. The reply carries the stacks used and the count
/// used today; the quest then ends with its rewards like a hand-in (a request with GAME_CLIENT_ENDQUEST_REQUEST, a
/// mission with GAME_CLIENT_COMMIT_SUBQUEST). A refusal names its reason and changes nothing.
/// </summary>
public sealed class QuestImmediateService(
    QuestImmediateCostRegistry costs,
    QuestLogService questLog,
    QuestService quests,
    CharacterCostService payments,
    ContentProgressService progress,
    ResetClockRegistry clock)
{
    /// <summary>Instant completions of <paramref name="questType"/> the character used since the last daily reset.</summary>
    public async Task<int> UsedTodayAsync(long characterId, int questType)
    {
        var counter = await progress.FindAsync(characterId, ContentKinds.QuestImmediate, questType);

        return counter is null || counter.Time < clock.LastDaily(UnixTime.Now) ? 0 : (int)counter.Value;
    }

    /// <summary>Today's instant completions per quest type, for the quest list.</summary>
    public async Task<List<_quest_immediately_complete_info>> InfosAsync(long characterId)
    {
        var infos = new List<_quest_immediately_complete_info>();
        foreach (var questType in QuestImmediateCostRegistry.QuestTypes)
        {
            var used = await UsedTodayAsync(characterId, questType);
            infos.Add(new _quest_immediately_complete_info { QuestType = questType, Count = used });
        }

        return infos;
    }

    /// <summary>Complete a taken quest at once, or refuse with the reason.</summary>
    public async Task CompleteAsync(PacketContext ctx, long characterId, int questIndex)
    {
        var cost = costs.Get(questIndex);
        var used = cost is null ? 0 : await UsedTodayAsync(characterId, cost.QuestType);
        var reply = new GAME_CLIENT_IMMEDIATELY_COMPLETE_QUEST { QuestIndex = questIndex, ImmediatelyCompleteCount = used };

        var paid = new List<_stack_item_info>();
        var refusal = await RefusalAsync(characterId, questIndex, cost, used);
        if (refusal == 0 && !await payments.TryPayAsync(characterId, [(cost!.CostUseId, cost.CostCount)], paid))
        {
            refusal = PacketError.ItemNotEnoughCount;
        }

        var result = refusal == 0 ? await FinishAsync(ctx, characterId, questIndex, cost!, used + 1) : null;
        if (refusal == 0 && result is null)
        {
            refusal = PacketError.WarpNotDoingQuest;
        }

        reply.Result = (int)refusal;
        if (result is not null)
        {
            reply.ImmediatelyCompleteCount = used + 1;
            reply.ImmediatelyCompleteUseItems.AddRange(paid);
        }

        await ctx.SendAsync(reply);

        if (result is not null)
        {
            await SendEndAsync(ctx, questIndex, cost!, result);
        }
    }

    private async Task<PacketError> RefusalAsync(long characterId, int questIndex, QuestImmediateCost? cost, int usedToday)
    {
        if (cost is null)
        {
            return PacketError.CommonCanNotUseContents;
        }

        var quest = await questLog.FindAsync(characterId, questIndex);
        if (quest is null)
        {
            return PacketError.WarpNotDoingQuest;
        }

        if (quest.State == QuestState.Completed)
        {
            return PacketError.AlreadyCompleteMissionquest;
        }

        return usedToday >= costs.DailyLimit(cost.QuestType) ? PacketError.QuestdailyAllClearRepeatCount : 0;
    }

    /// <summary>Count the use and end the quest; completing saves the payment and the count with its rewards.</summary>
    private async Task<QuestEndResult?> FinishAsync(
        PacketContext ctx,
        long characterId,
        int questIndex,
        QuestImmediateCost cost,
        int usedToday)
    {
        var counter = await progress.GetAsync(characterId, ContentKinds.QuestImmediate, cost.QuestType);
        counter.Value = usedToday;
        counter.Time = UnixTime.Now;
        ContentProgressService.Touch(counter);

        return await quests.CompleteAsync(ctx, characterId, questIndex, pushEnd: false);
    }

    private static async Task SendEndAsync(PacketContext ctx, int questIndex, QuestImmediateCost cost, QuestEndResult result)
    {
        if (cost.QuestType == QuestTable.RequestQuestType)
        {
            await ctx.SendAsync(RequestReplies.End(questIndex, result));
            return;
        }

        var committed = new GAME_CLIENT_COMMIT_SUBQUEST
        {
            QuestIndex = questIndex,
            Result = 0,
            State = (int)QuestState.Completed,
        };

        await ctx.SendAsync(PacketType.GameClientCommitSubquest, committed);
        await QuestRewardPush.SendAsync(ctx, result);
    }
}
