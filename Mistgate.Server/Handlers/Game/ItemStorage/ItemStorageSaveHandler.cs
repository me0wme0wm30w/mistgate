using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.ItemStorage;

/// <summary>
/// CLIENT_GAME_ITEM_STORAGE_SAVE {save_item[uid, count]}: backpack -> warehouse -> GAME_CLIENT_ITEM_STORAGE_SAVE.
/// </summary>
[Packet(PacketType.ClientGameItemStorageSave)]
public sealed class ItemStorageSaveHandler(StorageService storage)
    : PacketHandler<CLIENT_GAME_ITEM_STORAGE_SAVE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ITEM_STORAGE_SAVE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        ulong itemUid = req.SaveItem?.Itemuid ?? 0;
        var count = req.SaveItem?.Itemcount ?? 0;

        var (result, stored, left) = await storage.SaveAsync(characterId, StorageKind.Warehouse, itemUid, count);

        var reply = new GAME_CLIENT_ITEM_STORAGE_SAVE { Result = (uint)result };
        if (result == ItemOpsService.Ok)
        {
            await storage.SaveChangesAsync();

            reply.UpdateStorageItem = StorageService.View(stored!);
            if (left is null)
            {
                reply.DeleteItemUid = itemUid;
            }
            else
            {
                reply.UpdateInvenItem = ItemOpsService.View(left);
            }
        }

        await ctx.SendAsync(PacketType.GameClientItemStorageSave, reply);
    }
}
