using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Pet;

/// <summary>
/// CLIENT_GAME_EXTEND_PET_SLOT {slot_id}: open a pet deck slot with PET_DECK.OpenConditionItem* ->
/// GAME_CLIENT_EXTEND_PET_SLOT.
/// </summary>
[Packet(PacketType.ClientGameExtendPetSlot)]
public sealed class ExtendPetSlotHandler(ItemOpsService itemOps, GrowthService growth)
    : PacketHandler<CLIENT_GAME_EXTEND_PET_SLOT>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_EXTEND_PET_SLOT req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_EXTEND_PET_SLOT { SlotId = req.SlotId };
        var row = itemOps.Table("PET_DECK").Find("DeckSlotNum", req.SlotId);
        var slotGrowth = await growth.GetAsync(characterId, GrowthKind.PetSlot, req.SlotId);
        var changes = new ItemChanges();

        if (row is null)
        {
            reply.Result = ItemOpsService.ErrNotFound;
        }
        else if (slotGrowth.Level > 0)
        {
            reply.Result = ItemOpsService.ErrState;
        }
        else
        {
            var openCost = (row.Int("OpenConditionItemUseId"), row.Long("OpenConditionItemCount"));
            reply.Result = await itemOps.ChargeAsync(characterId, changes, [openCost]);

            if (reply.Result == ItemOpsService.Ok)
            {
                slotGrowth.Level = 1;
                await itemOps.SaveAsync();
            }
        }

        reply.DelItemList.AddRange(changes.Stacks);
        await ctx.SendAsync(PacketType.GameClientExtendPetSlot, reply);
    }
}
