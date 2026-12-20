using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_SWAP_JEWEL {item_uid, swap_jewel_slot[slot, jewel uid]}: replace a socketed jewel (old one returned).
/// No reply in this client build.
/// </summary>
[Packet(PacketType.ClientGameSwapJewel)]
public sealed class SwapJewelHandler(JewelService jewels) : PacketHandler<CLIENT_GAME_SWAP_JEWEL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SWAP_JEWEL req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var swap = req.SwapJewelSlot;
        if (swap is null)
        {
            return;
        }

        var changes = new ItemChanges();
        var result = await jewels.SocketAsync(characterId, req.ItemUid, (int)swap.JewelSlot, swap.JewelItemuid, changes);
        if (result != ItemOpsService.Ok)
        {
            return;
        }

        await jewels.SaveAsync();
        await ItemOpsService.PushAsync(ctx, changes);
    }
}
