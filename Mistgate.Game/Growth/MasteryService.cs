using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Growth;
using Mistgate.Domain.Mastery;
using Mistgate.Game.Items;
using Mistgate.GameData;
using Mistgate.Persistence;

namespace Mistgate.Game.Growth;

/// <summary>
/// Mastery slots (<see cref="CharacterMastery"/>): CHARACTER_MASTERY (ClassId, SlotNumber, MasteryCount) prices each level,
/// capped by CHARACTER_MASTERY_SLOT.SlotMaxLevel and the level-limit step (CHARACTER_MASTERY_LEVEL_LIMIT.MaxLv,
/// <see cref="GrowthKind.MasteryLimit"/>). Rates are out of 10000.
/// </summary>
public sealed class MasteryService(GameDbContext db, ItemOpsService itemOps, GrowthService growth)
{
    public const int RateScale = 10000;

    private const int MaterialColumns = 4;

    private DbSet<CharacterMastery> Masteries => db.Set<CharacterMastery>();

    public async Task<CharacterMastery> SlotAsync(long characterId, int slot)
    {
        var mastery = Masteries.Local.FirstOrDefault(m => m.CharacterId == characterId && m.SlotIndex == slot)
            ?? await Masteries.FirstOrDefaultAsync(m => m.CharacterId == characterId && m.SlotIndex == slot);

        if (mastery is null)
        {
            mastery = new CharacterMastery { CharacterId = characterId, SlotIndex = slot };
            Masteries.Add(mastery);
        }

        return mastery;
    }

    public async Task<int> LimitGradeAsync(long characterId)
    {
        var limit = await growth.FindAsync(characterId, GrowthKind.MasteryLimit, 0);

        return Math.Max(1, limit?.Grade ?? 1);
    }

    public CsvRow? LimitRow(int classId, int grade)
    {
        return itemOps.Table("CHARACTER_MASTERY_LEVEL_LIMIT").Rows
            .FirstOrDefault(row => row.Int("ClassID") == classId && row.Int("StepGrade") == grade);
    }

    public async Task<int> CapAsync(long characterId, int classId, int slot)
    {
        var slotMax = itemOps.Table("CHARACTER_MASTERY_SLOT").Find("SlotID", slot)?.Int("SlotMaxLevel") ?? int.MaxValue;
        var limitGrade = await LimitGradeAsync(characterId);
        var limit = LimitRow(classId, limitGrade)?.Int("MaxLv") ?? slotMax;

        return Math.Min(slotMax, limit);
    }

    /// <summary>One level attempt. Returns (error, success).</summary>
    public async Task<(int Result, bool Success)> UpgradeAsync(long characterId, int slot, ItemChanges changes)
    {
        var character = await itemOps.CharacterAsync(characterId);
        if (character is null)
        {
            return (ItemOpsService.ErrNotFound, false);
        }

        var mastery = await SlotAsync(characterId, slot);
        if (mastery.MasteryCount >= await CapAsync(characterId, character.ClassId, slot))
        {
            return (ItemOpsService.ErrMax, false);
        }

        var row = itemOps.Table("CHARACTER_MASTERY").Rows
            .FirstOrDefault(r => r.Int("ClassId") == character.ClassId
                && r.Int("SlotNumber") == slot
                && r.Int("MasteryCount") == mastery.MasteryCount + 1);

        if (row is null)
        {
            return (ItemOpsService.ErrMax, false);
        }

        var materials = ItemOpsService.Pairs(row, "MasteryItemUseId{0}", "MasteryItemUseId{0}Count", MaterialColumns);
        var cost = ItemOpsService.Cost(row, "MasteryCostValueType", "MasteryCostValue");

        var result = await itemOps.ChargeAsync(characterId, changes, materials, cost);
        if (result != ItemOpsService.Ok)
        {
            return (result, false);
        }

        var rate = row.Int("MasterySuccessProbability");
        var success = rate <= 0 || rate >= RateScale || Random.Shared.Next(RateScale) < rate;
        if (success)
        {
            mastery.MasteryCount++;
        }

        return (ItemOpsService.Ok, success);
    }

    public async Task<int> RaiseLimitAsync(long characterId, ItemChanges changes)
    {
        var character = await itemOps.CharacterAsync(characterId);
        if (character is null)
        {
            return ItemOpsService.ErrNotFound;
        }

        var limit = await growth.GetAsync(characterId, GrowthKind.MasteryLimit, 0);
        var grade = Math.Max(1, limit.Grade);

        var nextStep = LimitRow(character.ClassId, grade + 1);
        if (nextStep is null)
        {
            return ItemOpsService.ErrMax;
        }

        if (character.Level < nextStep.Int("CapNeedLevel"))
        {
            return ItemOpsService.ErrState;
        }

        var materials = ItemOpsService.Pairs(nextStep, "CapMaterialUseId{0}", "CapMaterialUseId{0}Count", MaterialColumns);
        var cost = ItemOpsService.Cost(nextStep, "CapStepCostType", "CapStepCost");

        var result = await itemOps.ChargeAsync(characterId, changes, materials, cost);
        if (result != ItemOpsService.Ok)
        {
            return result;
        }

        limit.Grade = grade + 1;

        return ItemOpsService.Ok;
    }

    public Task SaveAsync() => db.SaveChangesAsync();
}
