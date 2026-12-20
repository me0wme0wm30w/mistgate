using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Pets;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Pet;

/// <summary>
/// CLIENT_GAME_PET_LIST -> GAME_CLIENT_PET_LIST {current deck, deck slots, owned pets with grade and equipment}.
/// </summary>
[Packet(PacketType.ClientGamePetList)]
public sealed class PetListHandler(PetService pets, GrowthService growth, DeckService decks)
    : PacketHandler<CLIENT_GAME_PET_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PET_LIST req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var activeDeck = await decks.ActiveAsync(characterId, BindingKind.PetDeck);
        var reply = new GAME_CLIENT_PET_LIST { CurrentPetDeck = activeDeck };

        var deckBindings = await growth.BindingsAsync(characterId, BindingKind.PetDeck);
        var deckSlots = deckBindings
            .OrderBy(binding => binding.Owner)
            .ThenBy(binding => binding.Slot)
            .Select(binding => new _pet_deck_info
            {
                DeckId = (int)binding.Owner,
                SlotId = binding.Slot,
                PetTid = (int)binding.Value,
            });
        reply.PetDeckList.AddRange(deckSlots);

        var petGrowth = await growth.ListAsync(characterId, GrowthKind.Pet);
        var ownedPets = petGrowth.Where(pet => pet.Grade > 0).OrderBy(pet => pet.Key);
        foreach (var pet in ownedPets)
        {
            reply.PetInfoList.Add(await pets.ViewAsync(characterId, (int)pet.Key));
        }

        await ctx.SendAsync(PacketType.GameClientPetList, reply);
    }
}
