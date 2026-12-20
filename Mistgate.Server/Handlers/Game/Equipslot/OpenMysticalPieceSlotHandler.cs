using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Equipslot;

/// <summary>
/// CLIENT_GAME_OPEN_MYSTICAL_PIECE_SLOT {slot_index}: pay ITEM_SLOT_INFO (SlotType 6) MaterialUseId x MaterialItemCount
/// -> GAME_CLIENT_OPEN_MYSTICAL_PIECE_SLOT.
/// </summary>
[Packet(PacketType.ClientGameOpenMysticalPieceSlot)]
public sealed class OpenMysticalPieceSlotHandler(EquipService equip, GrowthService growth, ItemOpsService itemOps)
    : PacketHandler<CLIENT_GAME_OPEN_MYSTICAL_PIECE_SLOT>
{
    private const int MysticalPieceSlotType = 6;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_OPEN_MYSTICAL_PIECE_SLOT req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;

        var reply = new GAME_CLIENT_OPEN_MYSTICAL_PIECE_SLOT { SlotIndex = req.SlotIndex };
        var row = equip.SlotRow(MysticalPieceSlotType, req.SlotIndex);
        var slot = await growth.GetAsync(characterId, GrowthKind.MysticalPieceSlot, req.SlotIndex);
        var changes = new ItemChanges();

        if (row is null)
        {
            reply.Result = ItemOpsService.ErrNotFound;
        }
        else if (slot.Level > 0)
        {
            reply.Result = ItemOpsService.ErrState;
        }
        else
        {
            var material = (row.Int("MaterialUseId"), row.Long("MaterialItemCount"));
            reply.Result = await itemOps.ChargeAsync(characterId, changes, [material]);
            if (reply.Result == ItemOpsService.Ok)
            {
                slot.Level = 1;
                await itemOps.SaveAsync();
            }
        }

        reply.DelItemInfo.AddRange(changes.Stacks);

        await ctx.SendAsync(PacketType.GameClientOpenMysticalPieceSlot, reply);
    }
}
