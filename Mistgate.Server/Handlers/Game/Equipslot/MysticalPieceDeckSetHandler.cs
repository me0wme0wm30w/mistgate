using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Equipslot;

/// <summary>
/// CLIENT_GAME_MYSTICAL_PIECE_DECK_SET {deck_index, equip_slot, equip_item_uid}: slots that need opening
/// (ITEM_SLOT_INFO SlotType 6 with MaterialUseId) must be opened first -> GAME_CLIENT_MYSTICAL_PIECE_DECK_SET.
/// </summary>
[Packet(PacketType.ClientGameMysticalPieceDeckSet)]
public sealed class MysticalPieceDeckSetHandler(
    DeckService decks,
    EquipService equip,
    GrowthService growth,
    CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_MYSTICAL_PIECE_DECK_SET>
{
    private const int MysticalPieceSlotType = 6;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MYSTICAL_PIECE_DECK_SET req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var slot = equip.SlotRow(MysticalPieceSlotType, req.EquipSlot);
        bool needsOpen = slot is not null && slot.Int("MaterialUseId") > 0;

        int result;
        long previous = 0;
        if (needsOpen && !await IsSlotOpenAsync(characterId, req.EquipSlot))
        {
            result = ItemOpsService.ErrState;
        }
        else
        {
            (result, previous) = await decks.SetAsync(
                characterId,
                BindingKind.MysticalPieceDeck,
                req.DeckIndex,
                req.EquipSlot,
                req.EquipItemUid);
        }

        await ctx.SendAsync(PacketType.GameClientMysticalPieceDeckSet, new GAME_CLIENT_MYSTICAL_PIECE_DECK_SET
        {
            Result = result,
            DeckIndex = req.DeckIndex,
            EquipSlot = req.EquipSlot,
            EquipItemUid = req.EquipItemUid,
            UnequipItemUid = (ulong)previous,
        });

        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }

    private async Task<bool> IsSlotOpenAsync(long characterId, int equipSlot)
    {
        var openedSlot = await growth.FindAsync(characterId, GrowthKind.MysticalPieceSlot, equipSlot);

        return openedSlot?.Level > 0;
    }
}
