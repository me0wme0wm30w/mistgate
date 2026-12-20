using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Equipslot;

/// <summary>
/// CLIENT_GAME_EQUIP_ITEM {Position, ItemUID, SlotType}: wear an item (ITEM_SLOT_INFO checks), swapping out the old one
/// -> GAME_CLIENT_EQUIP_ITEM.
/// </summary>
[Packet(PacketType.ClientGameEquipItem)]
public sealed class EquipItemHandler(EquipService equip, CharacterStatsService stats)
    : PacketHandler<_packet_c_equipItem>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_equipItem req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var (result, old) = await equip.EquipAsync(characterId, (long)req.ItemUID, req.SlotType, req.Position);
        if (result == ItemOpsService.Ok)
        {
            await equip.SaveAsync();
        }

        await ctx.SendAsync(PacketType.GameClientEquipItem, new _packet_s_equipItem
        {
            Result = result,
            Position = req.Position,
            SlotType = req.SlotType,
            EquipItemUID = result == ItemOpsService.Ok ? req.ItemUID : 0,
            UnequipItemUID = (ulong)old,
        });

        if (result == ItemOpsService.Ok)
        {
            await stats.PushAsync(ctx, characterId);
        }
    }
}
