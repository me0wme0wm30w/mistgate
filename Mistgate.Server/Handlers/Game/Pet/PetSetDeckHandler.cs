using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Pets;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Pet;

/// <summary>
/// CLIENT_GAME_PET_SET_DECK {deck_id, slot_id, pet_tid}: place an owned pet into an open deck slot ->
/// GAME_CLIENT_PET_SET_DECK.
/// </summary>
[Packet(PacketType.ClientGamePetSetDeck)]
public sealed class PetSetDeckHandler(PetService pets, GrowthService growth, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_PET_SET_DECK>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PET_SET_DECK req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;

        int result;
        if (await pets.GradeAsync(characterId, req.PetTid) == 0)
        {
            result = ItemOpsService.ErrNotFound;
        }
        else if (!await pets.SlotOpenAsync(characterId, req.SlotId))
        {
            result = ItemOpsService.ErrState;
        }
        else
        {
            await PlaceInDeckAsync(characterId, req);
            result = ItemOpsService.Ok;
        }

        var reply = new GAME_CLIENT_PET_SET_DECK
        {
            Result = result,
            DeckId = req.DeckId,
            SlotId = req.SlotId,
            PetTid = req.PetTid,
        };
        await ctx.SendAsync(PacketType.GameClientPetSetDeck, reply);

        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }

    /// <summary>Moves the pet into the requested slot, clearing any other slot of the deck that held it.</summary>
    private async Task PlaceInDeckAsync(long characterId, CLIENT_GAME_PET_SET_DECK req)
    {
        var deckBindings = await growth.BindingsAsync(characterId, BindingKind.PetDeck, req.DeckId);
        var otherSlotsWithPet = deckBindings
            .Where(binding => binding.Value == req.PetTid && binding.Slot != req.SlotId);

        foreach (var binding in otherSlotsWithPet)
        {
            await growth.BindAsync(characterId, BindingKind.PetDeck, req.DeckId, binding.Slot, 0);
        }

        await growth.BindAsync(characterId, BindingKind.PetDeck, req.DeckId, req.SlotId, req.PetTid);
        await growth.SaveAsync();
    }
}
