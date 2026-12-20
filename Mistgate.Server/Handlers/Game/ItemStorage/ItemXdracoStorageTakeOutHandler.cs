using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.ItemStorage;

/// <summary>
/// CLIENT_GAME_ITEM_XDRACO_STORAGE_TAKE_OUT {take_out_item}: XDRACO storage -> backpack ->
/// GAME_CLIENT_ITEM_XDRACO_STORAGE_TAKE_OUT.
/// </summary>
[Packet(PacketType.ClientGameItemXdracoStorageTakeOut)]
public sealed class ItemXdracoStorageTakeOutHandler(StorageService storage)
    : PacketHandler<CLIENT_GAME_ITEM_XDRACO_STORAGE_TAKE_OUT>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ITEM_XDRACO_STORAGE_TAKE_OUT req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        ulong itemUid = req.TakeOutItem?.Itemuid ?? 0;
        var count = req.TakeOutItem?.Itemcount ?? 0;

        var (result, left, taken) = await storage.TakeOutAsync(characterId, StorageKind.Xdraco, itemUid, count);

        var reply = new GAME_CLIENT_ITEM_XDRACO_STORAGE_TAKE_OUT { Result = (uint)result };
        if (result == ItemOpsService.Ok)
        {
            await storage.SaveChangesAsync();

            reply.UpdateInvenItem = ItemOpsService.View(taken!);
            if (left is null)
            {
                reply.DeleteItemUid = itemUid;
            }
            else
            {
                reply.UpdateStorageItem = StorageService.View(left);
            }
        }

        await ctx.SendAsync(PacketType.GameClientItemXdracoStorageTakeOut, reply);
    }
}
