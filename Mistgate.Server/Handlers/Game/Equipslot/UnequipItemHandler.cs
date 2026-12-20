using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Equipslot;

/// <summary>
/// CLIENT_GAME_UNEQUIP_ITEM {equip_slot, slot_type}: take off the item in a slot -> GAME_CLIENT_UNEQUIP_ITEM.
/// </summary>
[Packet(PacketType.ClientGameUnequipItem)]
public sealed class UnequipItemHandler(EquipService equip, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_UNEQUIP_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UNEQUIP_ITEM req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var (result, old) = await equip.UnequipAsync(characterId, req.SlotType, req.EquipSlot);
        if (result == ItemOpsService.Ok)
        {
            await equip.SaveAsync();
        }

        await ctx.SendAsync(PacketType.GameClientUnequipItem, new GAME_CLIENT_UNEQUIP_ITEM
        {
            Result = result,
            EquipSlot = req.EquipSlot,
            SlotType = req.SlotType,
            UnequipItemUid = (ulong)old,
        });

        if (result == ItemOpsService.Ok)
        {
            await stats.PushAsync(ctx, characterId);
        }
    }
}
