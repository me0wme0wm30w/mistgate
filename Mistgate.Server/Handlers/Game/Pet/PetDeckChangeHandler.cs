using Mistgate.Domain.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Pet;

/// <summary>CLIENT_GAME_PET_DECK_CHANGE {deck_id}: switch the active pet deck -> GAME_CLIENT_PET_DECK_CHANGE.</summary>
[Packet(PacketType.ClientGamePetDeckChange)]
public sealed class PetDeckChangeHandler(DeckService decks, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_PET_DECK_CHANGE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PET_DECK_CHANGE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;

        int result = await decks.EnableAsync(characterId, BindingKind.PetDeck, req.DeckId);

        var reply = new GAME_CLIENT_PET_DECK_CHANGE { Result = result, DeckId = req.DeckId };
        await ctx.SendAsync(PacketType.GameClientPetDeckChange, reply);

        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
