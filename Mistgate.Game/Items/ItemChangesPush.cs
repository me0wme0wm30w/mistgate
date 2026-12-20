using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.Items;

/// <summary>
/// Sends what an <see cref="ItemChanges"/> holds for replies that do not carry it: granted items (stage-clear item update),
/// consumed stacks (item stack change, count 0 = gone) and currency balances (cost info). Call after saving, so granted
/// items carry their uid.
/// </summary>
public static class ItemChangesPush
{
    public static async Task SendAsync(PacketContext ctx, ItemChanges changes)
    {
        var granted = changes.Granted
            .Where(item => item.Id > 0 && item.StackCount > 0)
            .Distinct()
            .Select(ItemOpsService.View)
            .ToList();
        if (granted.Count > 0)
        {
            var update = new GAME_CLIENT_NOTIFY_STAGE_CLEAR_UPDATE_ITEM();
            update.UpdateItems.AddRange(granted);
            await ctx.SendAsync(PacketType.GameClientNotifyStageClearUpdateItem, update);
        }

        foreach (var stack in changes.Stacks)
        {
            var packet = new _packet_s_change_item_stack { ItemInfo = stack, IsInvenUse = true };
            await ctx.SendAsync(PacketType.GameClientChangeItemStack, packet);
        }

        if (changes.Costs.Count > 0)
        {
            var costInfo = new _packet_s_cost_info();
            costInfo.CostInfo.AddRange(changes.Costs);

            await ctx.SendAsync(PacketType.GameClientCostInfo, costInfo);
        }
    }
}
