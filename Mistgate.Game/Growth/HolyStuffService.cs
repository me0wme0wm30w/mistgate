using Mistgate.Domain.Growth;
using Mistgate.Game.Achievements;
using Mistgate.Game.Items;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Growth;

/// <summary>
/// Holy stuff (HOLYSTUFF / HOLYSTUFF_GRADE / HOLYSTUFF_LEVEL) as <see cref="GrowthKind.HolyStuff"/>: Grade (0 = locked),
/// Level = slot level within the grade (one slot, id 1). Level-up success rate HolyStuff_Success is out of 10000. The
/// grade reached counts on the Mystique stage play-data counter of its phase group.
/// </summary>
public sealed class HolyStuffService(ItemOpsService itemOps, GrowthService growth, PlayDataService playData)
{
    public const int SlotId = 1;
    public const int RateScale = 10000;

    private const int MaterialColumns = 4;

    public CsvRow? Def(int id) => itemOps.Table("HOLYSTUFF").Find("HolyStuffID", id);

    public CsvRow? GradeRow(int id, int grade)
    {
        return itemOps.Table("HOLYSTUFF_GRADE").Rows
            .FirstOrDefault(row => row.Int("HolyStuffId") == id && row.Int("HolyStuff_Grade") == grade);
    }

    public CsvRow? LevelRow(int id, int grade, int level)
    {
        return itemOps.Table("HOLYSTUFF_LEVEL").Rows
            .FirstOrDefault(row => row.Int("HolyStuffId") == id
                && row.Int("HolyStuff_Grade") == grade
                && row.Int("HolyStuff_Level") == level);
    }

    public static List<(int, long)> Needs(CsvRow row)
    {
        return ItemOpsService.Pairs(row, "HolyStuff_NeedUse{0:00}Id", "HolyStuff_NeedItem{0:00}Count", MaterialColumns);
    }

    public static _holy_stuff_info View(CharacterGrowth holyStuff)
    {
        var info = new _holy_stuff_info { HolyStuffId = (int)holyStuff.Key, HolyStuffGrade = holyStuff.Grade };
        info.SlotInfos.Add(new _holy_stuff_slot_info { SlotId = SlotId, SlotLevel = holyStuff.Level });

        return info;
    }

    public async Task<int> OpenAsync(long characterId, int id)
    {
        var definition = Def(id);
        var character = await itemOps.CharacterAsync(characterId);
        if (definition is null || character is null)
        {
            return ItemOpsService.ErrNotFound;
        }

        var requiredClass = definition.Int("ClassId");
        var wrongClass = requiredClass > 0 && requiredClass != character.ClassId;
        if (wrongClass || character.Level < definition.Int("HolyStuff_ConditionOpenLevel"))
        {
            return ItemOpsService.ErrState;
        }

        var holyStuff = await growth.GetAsync(characterId, GrowthKind.HolyStuff, id);
        if (holyStuff.Grade > 0)
        {
            return ItemOpsService.ErrState;
        }

        holyStuff.Grade = 1;

        return ItemOpsService.Ok;
    }

    public async Task<(int Result, bool Success)> LevelUpAsync(long characterId, int id, ItemChanges changes)
    {
        var holyStuff = await growth.FindAsync(characterId, GrowthKind.HolyStuff, id);
        if (holyStuff is null || holyStuff.Grade == 0)
        {
            return (ItemOpsService.ErrState, false);
        }

        var row = LevelRow(id, holyStuff.Grade, holyStuff.Level + 1);
        if (row is null)
        {
            return (ItemOpsService.ErrMax, false);
        }

        var result = await ChargeAsync(characterId, row, changes);
        if (result != ItemOpsService.Ok)
        {
            return (result, false);
        }

        var rate = row.Int("HolyStuff_Success");
        var success = rate <= 0 || rate >= RateScale || Random.Shared.Next(RateScale) < rate;
        if (success)
        {
            holyStuff.Level++;
        }

        return (ItemOpsService.Ok, success);
    }

    /// <summary>Next grade once the current grade's slot is at its max level (no further HOLYSTUFF_LEVEL row).</summary>
    public async Task<int> GradeUpAsync(long characterId, int id, ItemChanges changes)
    {
        var holyStuff = await growth.FindAsync(characterId, GrowthKind.HolyStuff, id);
        if (holyStuff is null || holyStuff.Grade == 0)
        {
            return ItemOpsService.ErrState;
        }

        var nextGrade = GradeRow(id, holyStuff.Grade + 1);
        if (nextGrade is null)
        {
            return ItemOpsService.ErrMax;
        }

        if (LevelRow(id, holyStuff.Grade, holyStuff.Level + 1) is not null)
        {
            return ItemOpsService.ErrState;
        }

        var character = await itemOps.CharacterAsync(characterId);
        if ((character?.Level ?? 0) < nextGrade.Int("HolyStuff_NeedLevel"))
        {
            return ItemOpsService.ErrState;
        }

        var result = await ChargeAsync(characterId, nextGrade, changes);
        if (result != ItemOpsService.Ok)
        {
            return result;
        }

        holyStuff.Grade++;
        holyStuff.Level = 0;

        var phaseGroup = Def(id)?.Int("PhaseGroupId") ?? 0;
        await playData.TrackAsync(null, characterId, PlayDataEvents.MystiqueStageReached(phaseGroup), holyStuff.Grade);

        return ItemOpsService.Ok;
    }

    public Task SaveAsync() => itemOps.SaveAsync();

    private Task<int> ChargeAsync(long characterId, CsvRow row, ItemChanges changes)
    {
        var cost = ItemOpsService.Cost(row, "HolyStuff_NeedCostId", "HolyStuff_NeedCostCount");

        return itemOps.ChargeAsync(characterId, changes, Needs(row), cost);
    }
}
