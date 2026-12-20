using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;

namespace Mistgate.Game.Items;

/// <summary>
/// Item decks (magic stone, mystical piece, magic orb): per deck index a set of slot -> item uid bindings, plus the active
/// deck index (<see cref="GrowthKind.ActiveDeck"/> keyed by the binding kind).
/// </summary>
public sealed class DeckService(GrowthService growth, ItemOpsService itemOps)
{
    public async Task<int> ActiveAsync(long characterId, BindingKind kind)
    {
        var activeDeck = await growth.FindAsync(characterId, GrowthKind.ActiveDeck, (int)kind);

        return activeDeck?.Level ?? 0;
    }

    public async Task<Dictionary<long, List<CharacterSlotBinding>>> DecksAsync(long characterId, BindingKind kind)
    {
        var bindings = await growth.BindingsAsync(characterId, kind);

        return bindings
            .GroupBy(binding => binding.Owner)
            .ToDictionary(deck => deck.Key, deck => deck.OrderBy(binding => binding.Slot).ToList());
    }

    /// <summary>Put an owned item into a deck slot (removing it from other slots of that deck); returns (error, previous uid).</summary>
    public async Task<(int Result, long Previous)> SetAsync(
        long characterId,
        BindingKind kind,
        int deck,
        int slot,
        ulong itemUid)
    {
        var item = await itemOps.FindAsync(characterId, itemUid);
        if (item is null)
        {
            return (ItemOpsService.ErrNotFound, 0);
        }

        var itemId = (long)itemUid;
        var deckBindings = await growth.BindingsAsync(characterId, kind, deck);
        var otherSlots = deckBindings.Where(binding => binding.Value == itemId && binding.Slot != slot);

        foreach (var binding in otherSlots)
        {
            await growth.BindAsync(characterId, kind, deck, binding.Slot, 0);
        }

        var previous = await growth.BindAsync(characterId, kind, deck, slot, itemId);
        await growth.SaveAsync();

        return (ItemOpsService.Ok, previous == itemId ? 0 : previous);
    }

    /// <summary>Empty a deck slot (when <paramref name="itemUid"/> is given it must be the item in it).</summary>
    public async Task<int> DelAsync(long characterId, BindingKind kind, int deck, int slot, ulong itemUid)
    {
        var binding = await growth.BindingAsync(characterId, kind, deck, slot);
        if (binding is null || (itemUid != 0 && binding.Value != (long)itemUid))
        {
            return ItemOpsService.ErrNotFound;
        }

        await growth.BindAsync(characterId, kind, deck, slot, 0);
        await growth.SaveAsync();

        return ItemOpsService.Ok;
    }

    public async Task<int> EnableAsync(long characterId, BindingKind kind, int deck, int maxDeck = 10)
    {
        if (deck < 0 || deck > maxDeck)
        {
            return ItemOpsService.ErrFailed;
        }

        var activeDeck = await growth.GetAsync(characterId, GrowthKind.ActiveDeck, (int)kind);
        activeDeck.Level = deck;
        await growth.SaveAsync();

        return ItemOpsService.Ok;
    }
}
