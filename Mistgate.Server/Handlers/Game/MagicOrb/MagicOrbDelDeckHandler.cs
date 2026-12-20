using Mistgate.Domain.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.MagicOrb;

/// <summary>
/// CLIENT_GAME_MAGIC_ORB_DEL_DECK {deck_id, slot_id, unequip_item_uid} -> GAME_CLIENT_MAGIC_ORB_DEL_DECK.
/// </summary>
[Packet(PacketType.ClientGameMagicOrbDelDeck)]
public sealed class MagicOrbDelDeckHandler(DeckService decks, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_MAGIC_ORB_DEL_DECK>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAGIC_ORB_DEL_DECK req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        int result = await decks.DelAsync(
            characterId,
            BindingKind.MagicOrbDeck,
            req.DeckId,
            req.SlotId,
            req.UnequipItemUid);

        await ctx.SendAsync(PacketType.GameClientMagicOrbDelDeck, new GAME_CLIENT_MAGIC_ORB_DEL_DECK
        {
            Result = result,
            DeckId = req.DeckId,
            SlotId = req.SlotId,
            UnequipItemUid = req.UnequipItemUid,
        });
        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
