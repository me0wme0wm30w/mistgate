using Mistgate.Domain.Growth;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Equipslot;

/// <summary>
/// CLIENT_GAME_MYSTICAL_PIECE_DECK_LIST -> GAME_CLIENT_MYSTICAL_PIECE_DECK_LIST {active deck, decks[slot -> item uid]}.
/// </summary>
[Packet(PacketType.ClientGameMysticalPieceDeckList)]
public sealed class MysticalPieceDeckListHandler(DeckService decks)
    : PacketHandler<CLIENT_GAME_MYSTICAL_PIECE_DECK_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MYSTICAL_PIECE_DECK_LIST req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;

        var activeDeck = await decks.ActiveAsync(characterId, BindingKind.MysticalPieceDeck);
        var reply = new GAME_CLIENT_MYSTICAL_PIECE_DECK_LIST { ActiveDeckIndex = activeDeck };

        var deckSlots = await decks.DecksAsync(characterId, BindingKind.MysticalPieceDeck);
        foreach (var (deck, slots) in deckSlots.OrderBy(entry => entry.Key))
        {
            var info = new _mystical_piece_deck_info { DeckIndex = (int)deck };
            info.SlotInfo.AddRange(slots.Select(slot => new _mystical_piece_slot_info
            {
                EquipSlot = slot.Slot,
                EquipItemUid = (ulong)slot.Value,
            }));
            reply.DeckInfo.Add(info);
        }

        await ctx.SendAsync(PacketType.GameClientMysticalPieceDeckList, reply);
    }
}
