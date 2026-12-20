using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_CHANGE_ITEM_LOCK {item_uid, is_lock} -> GAME_CLIENT_CHANGE_ITEM_LOCK (ITEM.Lockable must allow it).
/// </summary>
[Packet(PacketType.ClientGameChangeItemLock)]
public sealed class ChangeItemLockHandler(ItemOpsService itemOps) : PacketHandler<CLIENT_GAME_CHANGE_ITEM_LOCK>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHANGE_ITEM_LOCK req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var item = await itemOps.FindAsync(characterId, req.ItemUid);
        var reply = new GAME_CLIENT_CHANGE_ITEM_LOCK { ItemUid = req.ItemUid, IsLock = req.IsLock };

        if (item is null)
        {
            reply.Result = ItemOpsService.ErrNotFound;
        }
        else if (req.IsLock && itemOps.Def(item.ItemIndex)?.Int("Lockable") == 0)
        {
            reply.Result = ItemOpsService.ErrState;
            reply.IsLock = item.IsLocked;
        }
        else
        {
            item.IsLocked = req.IsLock;
            await itemOps.SaveAsync();
        }

        await ctx.SendAsync(PacketType.GameClientChangeItemLock, reply);
    }
}
