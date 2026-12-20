using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Growth;
using Mistgate.Domain.Items;
using Mistgate.Persistence;

namespace Mistgate.Game.Stats;

/// <summary>
/// Item part of <see cref="CharacterStatSources"/>: worn gear, active decks (magic stone / mystical piece / magic orb),
/// luxury costumes, pet gear, vehicle gear, set bonuses and pets.
/// </summary>
internal sealed class CharacterItemStats(GameDbContext db, StatTableRegistry tables, ItemStatSource itemStats)
{
    private const int PetGlobalAttributeCount = 2;
    private const int PetSkillSlotCount = 6;

    /// <summary>Adds the item stats and returns the equip slots of the worn gear.</summary>
    public async Task<HashSet<int>> CollectAsync(
        Character character,
        List<CharacterGrowth> growth,
        List<CharacterSlotBinding> bindings,
        StatAccumulator accumulator)
    {
        var petDeck = ActiveDeck(growth, BindingKind.PetDeck);
        var deckPets = bindings
            .Where(binding => binding.Kind == BindingKind.PetDeck && binding.Owner == petDeck && binding.Value > 0)
            .Select(binding => binding.Value)
            .ToHashSet();

        var slotted = SlottedItemSources(growth, bindings, deckPets);
        var items = await LoadItemsAsync(character, slotted.Keys.ToList());

        await ApplyItemsAsync(items, slotted, bindings, accumulator);

        accumulator.Source = StatSourceId.Equipment;
        var equippedSlots = items
            .Where(item => item.IsEquipped && item.EquipSlot is not null)
            .Select(item => item.EquipSlot!.Value)
            .ToHashSet();

        ApplySetBonuses(items, accumulator);

        accumulator.Source = StatSourceId.Spirit;
        ApplyPets(growth, deckPets, accumulator);

        return equippedSlots;
    }

    private static int ActiveDeck(List<CharacterGrowth> growth, BindingKind kind)
    {
        var deck = growth.FirstOrDefault(g => g.Kind == GrowthKind.ActiveDeck && g.Key == (int)kind);

        return deck?.Level ?? 0;
    }

    /// <summary>Stat source of a slotted (non-worn) item by the binding that holds it.</summary>
    private static int ItemSource(BindingKind kind) => kind switch
    {
        BindingKind.MagicStone or BindingKind.MagicStoneDeck => StatSourceId.MagicStone,
        BindingKind.MysticalPieceDeck => StatSourceId.MysticalPiece,
        BindingKind.MagicOrbDeck => StatSourceId.MagicalSoulOrb,
        BindingKind.LuxuryCostume => StatSourceId.Wearable,
        BindingKind.PetEquip => StatSourceId.Treasure,
        // vehicle gear: no STATUS_INFO row names mounts
        _ => 0,
    };

    /// <summary>Item uid -> stat source of every slotted item that counts (active decks, deck pets' gear...).</summary>
    private static Dictionary<long, int> SlottedItemSources(
        List<CharacterGrowth> growth,
        List<CharacterSlotBinding> bindings,
        HashSet<long> deckPets)
    {
        var slotted = new Dictionary<long, int>();

        foreach (var binding in bindings)
        {
            bool counts = binding.Kind switch
            {
                BindingKind.MagicStoneDeck or BindingKind.MysticalPieceDeck or BindingKind.MagicOrbDeck =>
                    binding.Owner == ActiveDeck(growth, binding.Kind),
                BindingKind.MagicStone or BindingKind.LuxuryCostume or BindingKind.VehicleItem => true,
                BindingKind.PetEquip => deckPets.Contains(binding.Owner),
                _ => false,
            };

            if (counts && binding.Value > 0)
            {
                slotted.TryAdd(binding.Value, ItemSource(binding.Kind));
            }
        }

        return slotted;
    }

    private async Task<List<InventoryItem>> LoadItemsAsync(Character character, List<long> slottedIds)
    {
        return await db.Items
            .AsNoTracking()
            .Include(item => item.RandomOptions)
            .Where(item => item.CharacterId == character.Id && (item.IsEquipped || slottedIds.Contains(item.Id)))
            .ToListAsync();
    }

    private async Task ApplyItemsAsync(
        List<InventoryItem> items,
        Dictionary<long, int> slotted,
        List<CharacterSlotBinding> bindings,
        StatAccumulator accumulator)
    {
        var itemIds = items.Select(item => item.Id).ToList();
        var extraOptions = itemIds.Count == 0
            ? []
            : await db.Set<ItemExtraOption>()
                .AsNoTracking()
                .Where(option => itemIds.Contains(option.ItemUid))
                .ToListAsync();

        var jewelsByItem = bindings
            .Where(binding => binding.Kind == BindingKind.Jewel && binding.Value > 0)
            .ToLookup(binding => binding.Owner, binding => binding.Value);
        var extraOptionsByItem = extraOptions.ToLookup(option => option.ItemUid);

        foreach (var item in items)
        {
            accumulator.Source = item.IsEquipped ? StatSourceId.Equipment : slotted.GetValueOrDefault(item.Id);
            itemStats.Apply(item, extraOptionsByItem[item.Id], jewelsByItem[item.Id], accumulator);
        }
    }

    /// <summary>Set bonuses: ITEM.SetGroupId of worn gear.</summary>
    private void ApplySetBonuses(List<InventoryItem> items, StatAccumulator accumulator)
    {
        var wornSets = items
            .Where(item => item.IsEquipped)
            .Select(item => tables.ItemDef(item.ItemIndex)?.Int("SetGroupId") ?? 0)
            .Where(setId => setId > 0)
            .GroupBy(setId => setId);

        foreach (var set in wornSets)
        {
            itemStats.ApplySet(set.Key, set.Count(), accumulator);
        }
    }

    /// <summary>
    /// Every owned pet's PET.Global_Attribute1/2; deck pets add their skills (PET.SkillId01..06 -> PET_SKILL).
    /// </summary>
    private void ApplyPets(List<CharacterGrowth> growth, HashSet<long> deckPets, StatAccumulator accumulator)
    {
        foreach (var pet in growth.Where(g => g.Kind == GrowthKind.Pet && g.Grade > 0))
        {
            if (tables.First("PET", ("PetId", pet.Key)) is not { } petRow)
            {
                continue;
            }

            accumulator.Add(StatTableRegistry.Pairs(
                petRow,
                "Global_Attribute{0}Type",
                "Global_Attribute{0}Value",
                PetGlobalAttributeCount));

            if (!deckPets.Contains(pet.Key))
            {
                continue;
            }

            var levelRow = tables.First("PET_LEVEL", ("TIER", petRow.Int("Tier")), ("Level", pet.Grade));
            int passiveLevel = levelRow?.Int("PassiveLv") ?? 1;

            for (var slot = 1; slot <= PetSkillSlotCount; slot++)
            {
                if (petRow.Int($"SkillId{slot:00}") is > 0 and var skillId)
                {
                    itemStats.AddPetSkill(skillId, Math.Max(1, passiveLevel), accumulator);
                }
            }
        }
    }
}
