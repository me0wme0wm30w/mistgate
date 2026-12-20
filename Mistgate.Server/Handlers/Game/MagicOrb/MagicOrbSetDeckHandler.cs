using Mistgate.Domain.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.MagicOrb;

/// <summary>
/// CLIENT_GAME_MAGIC_ORB_SET_DECK {deck_id, slot_id, equip_item_uid} -> GAME_CLIENT_MAGIC_ORB_SET_DECK.
/// </summary>
[Packet(PacketType.ClientGameMagicOrbSetDeck)]
public sealed class MagicOrbSetDeckHandler(DeckService decks, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_MAGIC_ORB_SET_DECK>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAGIC_ORB_SET_DECK req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var (result, previousItemUid) = await decks.SetAsync(
            characterId,
            BindingKind.MagicOrbDeck,
            req.DeckId,
            req.SlotId,
            req.EquipItemUid);

        await ctx.SendAsync(PacketType.GameClientMagicOrbSetDeck, new GAME_CLIENT_MAGIC_ORB_SET_DECK
        {
            Result = result,
            DeckId = req.DeckId,
            SlotId = req.SlotId,
            EquipItemUid = req.EquipItemUid,
            UnequipItemUid = (ulong)previousItemUid,
        });
        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
