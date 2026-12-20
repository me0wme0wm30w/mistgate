using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.Quests;

/// <summary>
/// The rewards of a quest whose turn-in reply carries none (a side quest's COMMIT_SUBQUEST holds only the quest and its
/// state): the new currency balances as COST_INFO and the granted items as a stage-clear item update.
/// </summary>
public static class QuestRewardPush
{
    public static async Task SendAsync(PacketContext ctx, QuestEndResult result)
    {
        if (result.Costs.Count > 0)
        {
            var costInfo = new _packet_s_cost_info();
            costInfo.CostInfo.AddRange(result.Costs);
            await ctx.SendAsync(PacketType.GameClientCostInfo, costInfo);
        }

        if (result.RewardItems.Count > 0)
        {
            var update = new GAME_CLIENT_NOTIFY_STAGE_CLEAR_UPDATE_ITEM();
            update.UpdateItems.AddRange(result.RewardItems);
            await ctx.SendAsync(PacketType.GameClientNotifyStageClearUpdateItem, update);
        }
    }
}
