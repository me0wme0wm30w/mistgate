using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.ItemStorage;

/// <summary>
/// CLIENT_GAME_XDRACO_STORAGE_ITEM_LOCK_CHECK: result 0 when the XDRACO storage holds no items of another character.
/// </summary>
[Packet(PacketType.ClientGameXdracoStorageItemLockCheck)]
public sealed class XdracoStorageItemLockCheckHandler(StorageService storage)
    : PacketHandler<CLIENT_GAME_XDRACO_STORAGE_ITEM_LOCK_CHECK>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_XDRACO_STORAGE_ITEM_LOCK_CHECK req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        bool otherCharacter = req.CharacterUid != 0 && (long)req.CharacterUid != characterId;

        int result = ItemOpsService.Ok;
        if (otherCharacter)
        {
            var otherItems = await storage.ListAsync((long)req.CharacterUid, StorageKind.Xdraco);
            if (otherItems.Count > 0)
            {
                result = ItemOpsService.ErrLocked;
            }
        }

        await ctx.SendAsync(
            PacketType.GameClientXdracoStorageItemLockCheck,
            new GAME_CLIENT_XDRACO_STORAGE_ITEM_LOCK_CHECK { Result = result });
    }
}
