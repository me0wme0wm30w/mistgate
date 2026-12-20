using Mistgate.Domain.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Pet;

/// <summary>CLIENT_GAME_PET_DEL_DECK {deck_id, slot_id}: empty a pet deck slot -> GAME_CLIENT_PET_DEL_DECK.</summary>
[Packet(PacketType.ClientGamePetDelDeck)]
public sealed class PetDelDeckHandler(DeckService decks, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_PET_DEL_DECK>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PET_DEL_DECK req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;

        int result = await decks.DelAsync(characterId, BindingKind.PetDeck, req.DeckId, req.SlotId, 0);

        var reply = new GAME_CLIENT_PET_DEL_DECK { Result = result, DeckId = req.DeckId, SlotId = req.SlotId };
        await ctx.SendAsync(PacketType.GameClientPetDelDeck, reply);

        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
