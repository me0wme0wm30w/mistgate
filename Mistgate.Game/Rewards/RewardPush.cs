using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.Rewards;

/// <summary>
/// Pushes what a <see cref="RewardBag"/> changed for replies that cannot carry it themselves: items (stage-clear item
/// update), consumed stacks (item stack change) and balances (cost info).
/// </summary>
public static class RewardPush
{
    public static async Task SendAsync(
        PacketContext ctx,
        RewardBag bag,
        bool items = true,
        bool stacks = true,
        bool costs = true)
    {
        if (items)
        {
            await SendItemsAsync(ctx, bag);
        }

        if (stacks)
        {
            foreach (var stack in bag.StackViews)
            {
                var change = new _packet_s_change_item_stack { ItemInfo = stack, IsInvenUse = true };
                await ctx.SendAsync(PacketType.GameClientChangeItemStack, change);
            }
        }

        if (costs && bag.Costs.Count > 0)
        {
            var costInfo = new _packet_s_cost_info();
            costInfo.CostInfo.AddRange(bag.CostInfos);
            await ctx.SendAsync(PacketType.GameClientCostInfo, costInfo);
        }
    }

    private static async Task SendItemsAsync(PacketContext ctx, RewardBag bag)
    {
        var views = bag.ItemViews.ToList();
        if (views.Count == 0)
        {
            return;
        }

        var update = new GAME_CLIENT_NOTIFY_STAGE_CLEAR_UPDATE_ITEM();
        update.UpdateItems.AddRange(views);
        await ctx.SendAsync(PacketType.GameClientNotifyStageClearUpdateItem, update);
    }
}
