using Mistgate.Domain.Growth;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Equipslot;

/// <summary>
/// CLIENT_GAME_MAGIC_STONE_DECK_LIST -> GAME_CLIENT_MAGIC_STONE_DECK_LIST {active deck, decks[slot -> item uid]}.
/// </summary>
[Packet(PacketType.ClientGameMagicStoneDeckList)]
public sealed class MagicStoneDeckListHandler(DeckService decks) : PacketHandler<CLIENT_GAME_MAGIC_STONE_DECK_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAGIC_STONE_DECK_LIST req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;

        var activeDeck = await decks.ActiveAsync(characterId, BindingKind.MagicStoneDeck);
        var reply = new GAME_CLIENT_MAGIC_STONE_DECK_LIST { ActiveDeckIndex = activeDeck };

        var deckSlots = await decks.DecksAsync(characterId, BindingKind.MagicStoneDeck);
        foreach (var (deck, slots) in deckSlots.OrderBy(entry => entry.Key))
        {
            var info = new MAGIC_STONE_DECK_INFO { DeckIndex = (int)deck };
            info.SlotInfo.AddRange(slots.Select(slot => new MAGIC_STONE_SLOT_INFO
            {
                EquipSlot = slot.Slot,
                EquipItemUid = (ulong)slot.Value,
            }));
            reply.DeckInfo.Add(info);
        }

        await ctx.SendAsync(PacketType.GameClientMagicStoneDeckList, reply);
    }
}
