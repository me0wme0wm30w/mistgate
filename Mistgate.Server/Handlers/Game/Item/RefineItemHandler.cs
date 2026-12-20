using Mistgate.Game.Achievements;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_REFINE_ITEM {refine_item_uid}: next ITEM_EQUIP_REFINE step of the item's ITEM_ATTRIBUTE.RefineGroup
/// (costs, materials, SuccessRate) -> GAME_CLIENT_REFINE_ITEM {refine_result 1 success / 0 fail}. Each attempt counts
/// on the Dragon Forge play-data counters.
/// </summary>
[Packet(PacketType.ClientGameRefineItem)]
public sealed class RefineItemHandler(ItemOpsService itemOps, CharacterStatsService stats, PlayDataService playData)
    : PacketHandler<CLIENT_GAME_REFINE_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REFINE_ITEM req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_REFINE_ITEM();
        var item = await itemOps.FindAsync(characterId, req.RefineItemUid);
        int refineGroup = item is null
            ? 0
            : itemOps.Table("ITEM_ATTRIBUTE").Find("ItemId", item.ItemIndex)?.Int("RefineGroup") ?? 0;
        var step = refineGroup == 0
            ? null
            : itemOps.Table("ITEM_EQUIP_REFINE")
                .Where("RefineGroup", refineGroup)
                .FirstOrDefault(row => row.Int("RefineStep") == item!.RefineStep + 1);
        var changes = new ItemChanges();

        if (item is null)
        {
            reply.Result = ItemOpsService.ErrNotFound;
        }
        else if (step is null)
        {
            reply.Result = ItemOpsService.ErrMax;
        }
        else
        {
            var costs = ItemOpsService.Cost(step, "ReqCostType1", "ReqCostValue1");
            costs.AddRange(ItemOpsService.Cost(step, "ReqCostType2", "ReqCostValue2"));
            var materials = ItemOpsService.Pairs(step, "ReqMaterialItemUseId{0}", "ReqMaterialValue{0}", 4);

            reply.Result = (uint)await itemOps.ChargeAsync(characterId, changes, materials, costs, exclude: [item.Id]);
            if (reply.Result == 0)
            {
                bool succeeded = ItemOpsService.Roll(step.Int("SuccessRate"));
                if (succeeded)
                {
                    item.RefineStep++;
                }

                reply.RefineResult = succeeded ? 1u : 0u;
                await itemOps.SaveAsync();
                await playData.RecordAsync(ctx, characterId, PlayDataEvents.DragonForged(succeeded));
            }
        }

        if (item is not null)
        {
            reply.RefineItem = ItemOpsService.View(item);
        }

        reply.CostInfo.AddRange(changes.Costs);
        reply.MaterialItems.AddRange(changes.Stacks);

        await ctx.SendAsync(PacketType.GameClientRefineItem, reply);
        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
