using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Buildings;
using Mistgate.Domain.Growth;
using Mistgate.Domain.Items;
using Mistgate.Domain.Mastery;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Characters;

/// <summary>
/// The growth part of the other-character view: mastery total, great building steps, pets (all owned, and the ones of
/// the active pet deck with their equipment), jewels set in worn gear, potential levels per node category and holy
/// stuff grades per phase group.
/// </summary>
public sealed class CharacterGrowthViewService(GameDbContext db, GameTables data)
{
    public async Task FillAsync(_other_user_ui_info info, long targetId, IReadOnlyCollection<InventoryItem> items)
    {
        info.MasteryLevelCount = await db.Set<CharacterMastery>()
            .Where(mastery => mastery.CharacterId == targetId)
            .SumAsync(mastery => mastery.MasteryCount);

        var buildings = await db.Set<GreatBuilding>()
            .AsNoTracking()
            .Where(building => building.CharacterId == targetId && building.Opened)
            .OrderBy(building => building.BuildingUid)
            .ToListAsync();
        info.GreatBuildingInfo.AddRange(buildings.Select(building => new _other_user_ui_great_building_info
        {
            BuildingId = (uint)building.BuildingUid,
            Level = building.Level,
        }));

        var growth = await db.Set<CharacterGrowth>().AsNoTracking().Where(row => row.CharacterId == targetId).ToListAsync();
        var bindings = await db.Set<CharacterSlotBinding>().AsNoTracking().Where(row => row.CharacterId == targetId).ToListAsync();

        AddPets(info, growth, bindings);
        info.JewelCount = JewelCount(items, bindings);
        AddPotential(info, growth);
        AddHolyStuff(info, growth);
    }

    private static void AddPets(_other_user_ui_info info, List<CharacterGrowth> growth, List<CharacterSlotBinding> bindings)
    {
        var grades = growth
            .Where(row => row.Kind == GrowthKind.Pet && row.Grade > 0)
            .ToDictionary(row => (int)row.Key, row => row.Grade);

        info.PetList.AddRange(grades.OrderBy(pet => pet.Key).Select(pet => new _pet_info
        {
            Tid = pet.Key,
            Grade = pet.Value,
            EquipItemList = { Equipment(bindings, pet.Key) },
        }));

        var activeDeck = growth
            .FirstOrDefault(row => row.Kind == GrowthKind.ActiveDeck && row.Key == (int)BindingKind.PetDeck)?.Level ?? 0;
        var deckPets = bindings
            .Where(binding => binding.Kind == BindingKind.PetDeck && binding.Owner == activeDeck && binding.Value > 0)
            .OrderBy(binding => binding.Slot);

        info.CurrPetInfoList.AddRange(deckPets.Select(binding => new _other_pet_info
        {
            Tid = (int)binding.Value,
            Grade = grades.GetValueOrDefault((int)binding.Value),
            SlotId = binding.Slot,
            EquipItemList = { Equipment(bindings, (int)binding.Value) },
        }));
    }

    private static IEnumerable<_pet_equip_item_info> Equipment(List<CharacterSlotBinding> bindings, int petTid)
    {
        return bindings
            .Where(binding => binding.Kind == BindingKind.PetEquip && binding.Owner == petTid && binding.Value > 0)
            .OrderBy(binding => binding.Slot)
            .Select(binding => new _pet_equip_item_info { SlotId = binding.Slot, ItemUid = (ulong)binding.Value });
    }

    /// <summary>Jewels set in the gear the character wears.</summary>
    private static int JewelCount(IReadOnlyCollection<InventoryItem> items, List<CharacterSlotBinding> bindings)
    {
        var worn = items.Where(item => item.IsEquipped).Select(item => item.Id).ToHashSet();

        return bindings.Count(binding => binding.Kind == BindingKind.Jewel && binding.Value > 0 && worn.Contains(binding.Owner));
    }

    /// <summary>Potential levels added up per POTENTIAL.Node_Category.</summary>
    private void AddPotential(_other_user_ui_info info, List<CharacterGrowth> growth)
    {
        var potential = data.Table("POTENTIAL");
        var totals = growth
            .Where(row => row.Kind == GrowthKind.Potential && row.Level > 0)
            .Select(row => (Category: potential.Find("Potential_Id", (int)row.Key)?.Int("Node_Category") ?? 0, row.Level))
            .Where(node => node.Category > 0)
            .GroupBy(node => node.Category)
            .OrderBy(category => category.Key);

        info.PotentialLevelList.AddRange(totals.Select(category => new _other_user_ui_potential_level_info
        {
            NodeCategory = (uint)category.Key,
            TotalLevel = (uint)category.Sum(node => node.Level),
        }));
    }

    /// <summary>Highest opened holy stuff grade per HOLYSTUFF.PhaseGroupId.</summary>
    private void AddHolyStuff(_other_user_ui_info info, List<CharacterGrowth> growth)
    {
        var holyStuff = data.Table("HOLYSTUFF");
        var grades = growth
            .Where(row => row.Kind == GrowthKind.HolyStuff && row.Grade > 0)
            .Select(row => (Group: holyStuff.Find("HolyStuffID", (int)row.Key)?.Int("PhaseGroupId") ?? 0, row.Grade))
            .Where(stuff => stuff.Group > 0)
            .GroupBy(stuff => stuff.Group)
            .OrderBy(group => group.Key);

        info.HolyStuffInfo.AddRange(grades.Select(group => new _other_user_ui_holy_stuff_info
        {
            PhaseGroupId = (uint)group.Key,
            Grade = (uint)group.Max(stuff => stuff.Grade),
        }));
    }
}
