using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_DRAGONGEAR_TRANSFER {transfer_item_uid}: turn a dragon gear into DRAGONGEAR_TRANSFER.After_ItemId (row
/// by the item's use id), paying MaterialItemUseId0n / MaterialCost* -> GAME_CLIENT_DRAGONGEAR_TRANSFER.
/// </summary>
[Packet(PacketType.ClientGameDragongearTransfer)]
public sealed class DragongearTransferHandler(ItemOpsService itemOps, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_DRAGONGEAR_TRANSFER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DRAGONGEAR_TRANSFER req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_DRAGONGEAR_TRANSFER();
        var item = await itemOps.FindAsync(characterId, req.TransferItemUid);
        var transfer = item is null
            ? null
            : itemOps.Table("DRAGONGEAR_TRANSFER").Rows
                .FirstOrDefault(row => itemOps.Matches(item, row.Int("Before_UseId")));
        var changes = new ItemChanges();

        if (item is null)
        {
            reply.Result = ItemOpsService.ErrNotFound;
        }
        else if (transfer is null || itemOps.Def(transfer.Int("After_ItemId")) is null)
        {
            reply.Result = ItemOpsService.ErrState;
        }
        else
        {
            var materials = ItemOpsService.Pairs(transfer, "MaterialItemUseId{0:00}", "MaterialItemCount{0:00}", 3);
            var costs = ItemOpsService.Cost(transfer, "MaterialCostType", "MaterialCostValue");
            reply.Result = (uint)await itemOps.ChargeAsync(characterId, changes, materials, costs, exclude: [item.Id]);

            if (reply.Result == 0)
            {
                item.ItemIndex = transfer.Int("After_ItemId");
                await itemOps.SaveAsync();
            }
        }

        if (item is not null)
        {
            reply.TransferItem = ItemOpsService.View(item);
        }

        reply.CostInfo.AddRange(changes.Costs);
        reply.MaterialItems.AddRange(changes.Stacks);

        await ctx.SendAsync(PacketType.GameClientDragongearTransfer, reply);
        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
