using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Pets;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Pet;

/// <summary>
/// CLIENT_GAME_PET_EQUIP_ITEM {pet_tid, slot_id, item_uid}: equip an item on an owned pet (slots =
/// PET_LEVEL.EquipSlotCnt) -> GAME_CLIENT_PET_EQUIP_ITEM {del_item_uid = item taken off}.
/// </summary>
[Packet(PacketType.ClientGamePetEquipItem)]
public sealed class PetEquipItemHandler(
    PetService pets,
    GrowthService growth,
    ItemOpsService itemOps,
    CharacterStatsService stats) : PacketHandler<CLIENT_GAME_PET_EQUIP_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PET_EQUIP_ITEM req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        long itemUid = (long)req.ItemUid;
        var reply = new GAME_CLIENT_PET_EQUIP_ITEM { PetTid = req.PetTid, SlotId = req.SlotId, ItemUid = req.ItemUid };
        int equipSlots = await pets.EquipSlotsAsync(characterId, req.PetTid);

        if (await itemOps.FindAsync(characterId, req.ItemUid) is null)
        {
            reply.Result = ItemOpsService.ErrNotFound;
        }
        else if (req.SlotId < 1 || req.SlotId > Math.Max(1, equipSlots))
        {
            reply.Result = ItemOpsService.ErrState;
        }
        else
        {
            await growth.UnbindValueAsync(characterId, BindingKind.PetEquip, itemUid);
            long previous = await growth.BindAsync(characterId, BindingKind.PetEquip, req.PetTid, req.SlotId, itemUid);
            await growth.SaveAsync();

            reply.DelItemUid = previous == itemUid ? 0 : (ulong)previous;
        }

        await ctx.SendAsync(PacketType.GameClientPetEquipItem, reply);
        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
