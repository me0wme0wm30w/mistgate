using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_TRANSFER_ITEM {target_item_uid, material_item_uid}: move the material item's enhancement onto the target
/// and use up the material (see <see cref="TransferService"/>) -> GAME_CLIENT_TRANSFER_ITEM {result, target_item,
/// del_material_item_uid}.
/// </summary>
[Packet(PacketType.ClientGameTransferItem)]
public sealed class TransferItemHandler(TransferService transfer, ItemOpsService itemOps)
    : PacketHandler<CLIENT_GAME_TRANSFER_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_TRANSFER_ITEM req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var target = await itemOps.FindAsync(characterId, req.TargetItemUid);
        var material = await itemOps.FindAsync(characterId, req.MaterialItemUid);
        var changes = new ItemChanges();

        var result = await transfer.TransferAsync(characterId, target, material, changes);
        var reply = new GAME_CLIENT_TRANSFER_ITEM { Result = (uint)result };

        if (result == 0)
        {
            await transfer.SaveAsync();

            reply.TargetItem = ItemOpsService.View(target!);
            reply.DelMaterialItemUid = req.MaterialItemUid;
        }

        await ctx.SendAsync(PacketType.GameClientTransferItem, reply);
    }
}
