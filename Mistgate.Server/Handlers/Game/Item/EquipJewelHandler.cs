using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_EQUIP_JEWEL {item_uid, equip_jewel_slots[slot, jewel uid]}: socket jewels. No reply in this client
/// build; changes are pushed.
/// </summary>
[Packet(PacketType.ClientGameEquipJewel)]
public sealed class EquipJewelHandler(JewelService jewels) : PacketHandler<CLIENT_GAME_EQUIP_JEWEL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_EQUIP_JEWEL req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        var anySocketed = false;
        foreach (var slot in req.EquipJewelSlots)
        {
            var result = await jewels.SocketAsync(
                characterId,
                req.ItemUid,
                (int)slot.JewelSlot,
                slot.JewelItemuid,
                changes);
            anySocketed |= result == ItemOpsService.Ok;
        }

        if (!anySocketed)
        {
            return;
        }

        await jewels.SaveAsync();
        await ItemOpsService.PushAsync(ctx, changes);
    }
}
