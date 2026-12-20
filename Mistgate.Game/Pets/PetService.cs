using Mistgate.Domain.Growth;
using Mistgate.Game.Achievements;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Pets;

/// <summary>
/// Pets: owned pets and their grade (<see cref="GrowthKind.Pet"/>), pet decks (<see cref="BindingKind.PetDeck"/>: deck -> slot -> pet),
/// pet equipment (<see cref="BindingKind.PetEquip"/>: pet -> slot -> item uid). Tables: PET, PET_LEVEL, PET_DECK. Unlocking
/// a pet (by its tier) and each grade-up attempt count on the spirit play-data counters.
/// </summary>
public sealed class PetService(ItemOpsService itemOps, GrowthService growth, PlayDataService playData)
{
    private const int LevelOpenCondition = 1;

    public CsvRow? Def(int petTid) => itemOps.Table("PET").Find("PetId", petTid);

    public CsvRow? Level(int tier, int level)
    {
        return itemOps.Table("PET_LEVEL").Rows
            .FirstOrDefault(row => row.Int("TIER") == tier && row.Int("Level") == level);
    }

    public int MaxGrade(int tier)
    {
        return itemOps.Table("PET_LEVEL").Rows
            .Where(row => row.Int("TIER") == tier)
            .Select(row => row.Int("Level"))
            .DefaultIfEmpty(1)
            .Max();
    }

    public async Task<int> GradeAsync(long characterId, int petTid)
    {
        var pet = await growth.FindAsync(characterId, GrowthKind.Pet, petTid);

        return pet?.Grade ?? 0;
    }

    public async Task<_pet_info> ViewAsync(long characterId, int petTid)
    {
        var info = new _pet_info { Tid = petTid, Grade = await GradeAsync(characterId, petTid) };
        var equipment = await growth.BindingsAsync(characterId, BindingKind.PetEquip, petTid);

        info.EquipItemList.AddRange(equipment
            .OrderBy(binding => binding.Slot)
            .Select(binding => new _pet_equip_item_info { SlotId = binding.Slot, ItemUid = (ulong)binding.Value }));

        return info;
    }

    public async Task<int> UnlockAsync(long characterId, int petTid, ItemChanges changes)
    {
        var definition = Def(petTid);
        if (definition is null)
        {
            return ItemOpsService.ErrNotFound;
        }

        var pet = await growth.GetAsync(characterId, GrowthKind.Pet, petTid);
        if (pet.Grade > 0)
        {
            return ItemOpsService.ErrState;
        }

        var needUseId = definition.Int("UnlockNeedItemUseId");
        var neededItem = needUseId > 0 ? needUseId : definition.Int("UnlockNeedItemId");

        var chargeResult = await itemOps.ChargeAsync(
            characterId,
            changes,
            [(neededItem, Math.Max(1, definition.Long("UnlockNeedItemCount")))]);
        if (chargeResult != ItemOpsService.Ok)
        {
            return chargeResult;
        }

        pet.Grade = 1;
        await playData.TrackAsync(null, characterId, PlayDataEvents.SpiritObtained(definition.Int("Tier")));

        return ItemOpsService.Ok;
    }

    /// <summary>Grade up (PET GradeUpNeed* costs, PET_LEVEL.LvUpSuccessRate). Returns (error, success).</summary>
    public async Task<(int Result, bool Success)> UpgradeAsync(long characterId, int petTid, ItemChanges changes)
    {
        var definition = Def(petTid);
        var pet = await growth.FindAsync(characterId, GrowthKind.Pet, petTid);
        if (definition is null || pet is null || pet.Grade == 0)
        {
            return (ItemOpsService.ErrNotFound, false);
        }

        var tier = definition.Int("Tier");
        if (pet.Grade >= MaxGrade(tier))
        {
            return (ItemOpsService.ErrMax, false);
        }

        var levelRow = Level(tier, pet.Grade);
        var chargeResult = await itemOps.ChargeAsync(
            characterId,
            changes,
            UpgradeMaterials(definition, levelRow),
            UpgradeCosts(definition, levelRow));
        if (chargeResult != ItemOpsService.Ok)
        {
            return (chargeResult, false);
        }

        var successRate = levelRow?.Int("LvUpSuccessRate") ?? 0;
        var succeeded = successRate <= 0 || ItemOpsService.Roll(successRate);
        if (succeeded)
        {
            pet.Grade++;
        }

        await playData.TrackAsync(null, characterId, PlayDataEvents.SpiritTranscended());

        return (ItemOpsService.Ok, succeeded);
    }

    /// <summary>Equipment slots of a pet at its grade (PET_LEVEL.EquipSlotCnt).</summary>
    public async Task<int> EquipSlotsAsync(long characterId, int petTid)
    {
        var definition = Def(petTid);
        var grade = await GradeAsync(characterId, petTid);
        if (definition is null || grade == 0)
        {
            return 0;
        }

        return Level(definition.Int("Tier"), grade)?.Int("EquipSlotCnt") ?? 0;
    }

    /// <summary>Whether a pet deck slot is open: PET_DECK OpenConditionType 1 = character level, otherwise bought (<see cref="GrowthKind.PetSlot"/>).</summary>
    public async Task<bool> SlotOpenAsync(long characterId, int slot)
    {
        var deckRow = itemOps.Table("PET_DECK").Find("DeckSlotNum", slot);
        if (deckRow is null)
        {
            return false;
        }

        if (deckRow.Int("OpenConditionItemUseId") > 0)
        {
            var bought = await growth.FindAsync(characterId, GrowthKind.PetSlot, slot);
            return bought?.Level > 0;
        }

        if (deckRow.Int("OpenConditionType") != LevelOpenCondition)
        {
            return true;
        }

        var character = await itemOps.CharacterAsync(characterId);

        return (character?.Level ?? 0) >= deckRow.Int("OpenConditionValue");
    }

    public Task SaveAsync() => itemOps.SaveAsync();

    private static List<(int, long)> UpgradeMaterials(CsvRow definition, CsvRow? levelRow)
    {
        var petItemCount = Math.Max(
            definition.Long("GradeUpNeedItemCount01"),
            levelRow?.Long("LvUpNeedPetItemCount") ?? 0);
        var materials = new List<(int, long)>
        {
            (definition.Int("LvUpNeedPetItemUseId"), petItemCount),
            (definition.Int("GradeUpNeedItemUseId02"), definition.Long("GradeUpNeedItemCount02")),
        };

        if (levelRow is not null)
        {
            materials.Add((levelRow.Int("LvUpNeedItemUseId01"), levelRow.Long("LvUpNeedItemCount01")));
        }

        return materials;
    }

    private static List<(int Type, long Amount)> UpgradeCosts(CsvRow definition, CsvRow? levelRow)
    {
        var costs = ItemOpsService.Cost(definition, "GradeUpNeedCostType", "GradeUpNeedCostValue");

        if (levelRow is not null)
        {
            costs.AddRange(ItemOpsService.Cost(levelRow, "LvUpNeedCostType01", "LvUpNeedCostValue01"));
            costs.AddRange(ItemOpsService.Cost(levelRow, "LvUpNeedCostType02", "LvUpNeedCostValue02"));
        }

        return costs;
    }
}
