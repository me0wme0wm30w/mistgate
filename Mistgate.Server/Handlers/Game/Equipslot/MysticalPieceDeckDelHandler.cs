using Mistgate.Domain.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Equipslot;

/// <summary>
/// CLIENT_GAME_MYSTICAL_PIECE_DECK_DEL {deck_index, unequip_slot, unequip_item_uid} ->
/// GAME_CLIENT_MYSTICAL_PIECE_DECK_DEL.
/// </summary>
[Packet(PacketType.ClientGameMysticalPieceDeckDel)]
public sealed class MysticalPieceDeckDelHandler(DeckService decks, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_MYSTICAL_PIECE_DECK_DEL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MYSTICAL_PIECE_DECK_DEL req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        int result = await decks.DelAsync(
            characterId,
            BindingKind.MysticalPieceDeck,
            req.DeckIndex,
            req.UnequipSlot,
            req.UnequipItemUid);

        await ctx.SendAsync(PacketType.GameClientMysticalPieceDeckDel, new GAME_CLIENT_MYSTICAL_PIECE_DECK_DEL
        {
            Result = result,
            DeckIndex = req.DeckIndex,
            UnequipSlot = req.UnequipSlot,
            UnequipItemUid = req.UnequipItemUid,
        });

        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
