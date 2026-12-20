using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Buildings;
using Mistgate.Domain.Items;
using Mistgate.Domain.Quests;
using Mistgate.Game.Achievements;
using Mistgate.Game.Items;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Growth;

/// <summary>
/// Great buildings (GREAT_BUILDING / GREAT_BUILDING_STEP / GREAT_BUILDING_TREASURE), per character: open, timed step upgrades
/// paid by NeedType01..04 (1 = cost, sub = MoneyId; 2 = item) once the step's achievement / building conditions hold,
/// harvests of ManufactureKind once per hour.
/// </summary>
public sealed class GreatBuildingService(
    GameDbContext db,
    GameTables data,
    InventoryService inventory,
    AchievementService achievements)
{
    public const int StateIdle = 0;
    public const int StateUpgrading = 1;
    public const int NeedTypeCost = 1;
    public const int NeedTypeItem = 2;
    public const int OpenConditionLevel = 1;
    public const int OpenConditionAchievement = 2;
    public const int OpenConditionBuildingStep = 3;
    public const int OpenConditionQuest = 4;
    public const int HarvestIntervalSeconds = 3600;

    private const int OpenConditionCount = 3;
    private const int StepConditionCount = 3;
    private const int NeedCount = 4;

    private DbSet<GreatBuilding> Set => db.Set<GreatBuilding>();

    public IReadOnlyList<CsvRow> Rows => data.Table("GREAT_BUILDING").Rows;

    public CsvRow? Def(int buildingId) => data.Table("GREAT_BUILDING").Find("GreatBuildingId", buildingId);

    public CsvRow? Step(int buildingId, int step) =>
        data.Table("GREAT_BUILDING_STEP")
            .Where("GreatBuildingId", buildingId)
            .FirstOrDefault(row => row.Int("BuildingStep") == step);

    public Task<List<GreatBuilding>> ListAsync(long characterId) =>
        Set.Where(building => building.CharacterId == characterId).ToListAsync();

    public async Task<GreatBuilding> GetAsync(long characterId, int buildingId)
    {
        var building = await Set.FirstOrDefaultAsync(row => row.CharacterId == characterId && row.BuildingUid == buildingId);
        if (building is null)
        {
            building = new GreatBuilding { CharacterId = characterId, BuildingUid = buildingId };
            Set.Add(building);
        }

        return building;
    }

    /// <summary>Finishes an upgrade whose timer ran out. Returns true if the level changed.</summary>
    public static bool Settle(GreatBuilding building)
    {
        if (building.UpgradeEndAt == 0 || building.UpgradeEndAt > UnixTime.Now)
        {
            return false;
        }

        building.UpgradeEndAt = 0;
        building.Level++;

        return true;
    }

    public _great_building_info View(GreatBuilding? building, int buildingId)
    {
        var upgrading = building is { UpgradeEndAt: > 0 };

        return new _great_building_info
        {
            BuildingUid = buildingId,
            Opened = building?.Opened == true ? 1 : 0,
            UpgradeLevel = building?.Level ?? 0,
            UpgradeProcessState = upgrading ? StateUpgrading : StateIdle,
            ProcessRemainTime = upgrading ? Math.Max(0, building!.UpgradeEndAt - UnixTime.Now) : 0,
            LastHarvestTime = building?.LastHarvestTime ?? 0,
            TreasureCount = building?.TreasureCount ?? 0,
            ProductCount = ProductCount(building, buildingId),
        };
    }

    private int ProductCount(GreatBuilding? building, int buildingId)
    {
        if (building is null || Step(buildingId, building.Level) is not { } step)
        {
            return 0;
        }

        return Math.Max(0, step.Int("ManufactureNum"));
    }

    /// <summary>
    /// GREAT_BUILDING OpenCondition01..03, all must hold: type 1 = character level of at least Value, 2 = achievement
    /// Value achieved, 3 = great building Value upgraded to step Num, 4 = quest Num completed (type 0 = unused).
    /// </summary>
    public async Task<bool> CanOpenAsync(long characterId, CsvRow definition, int characterLevel)
    {
        for (var condition = 1; condition <= OpenConditionCount; condition++)
        {
            var type = definition.Int($"OpenConditionType0{condition}");
            var value = definition.Int($"OpenConditionValue0{condition}");
            var number = definition.Int($"OpenConditionNum0{condition}");

            var met = type switch
            {
                OpenConditionLevel => characterLevel >= value,
                OpenConditionAchievement => await achievements.IsAchievedAsync(characterId, value),
                OpenConditionBuildingStep => await StepReachedAsync(characterId, value, number),
                OpenConditionQuest => await IsQuestCompletedAsync(characterId, number),
                _ => true,
            };

            if (!met)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// GREAT_BUILDING_STEP conditions of a step: every AchievementIdCondition01..03 achieved and every
    /// BuildingIdCondition01..03 (a BuildingStepId of another great building) reached.
    /// </summary>
    public async Task<bool> StepConditionsMetAsync(long characterId, CsvRow step)
    {
        for (var condition = 1; condition <= StepConditionCount; condition++)
        {
            var achievementId = step.Int($"AchievementIdCondition0{condition}");
            if (achievementId > 0 && !await achievements.IsAchievedAsync(characterId, achievementId))
            {
                return false;
            }

            var requiredStepId = step.Int($"BuildingIdCondition0{condition}");
            var requiredStep = data.Table("GREAT_BUILDING_STEP").Find("BuildingStepId", requiredStepId);
            if (requiredStep is not null
                && !await StepReachedAsync(characterId, requiredStep.Int("GreatBuildingId"), requiredStep.Int("BuildingStep")))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether the character's great building has reached <paramref name="step"/> (a finished timer counts).</summary>
    private async Task<bool> StepReachedAsync(long characterId, int buildingId, int step)
    {
        var building = await Set.FirstOrDefaultAsync(row => row.CharacterId == characterId && row.BuildingUid == buildingId);
        if (building is null || !building.Opened)
        {
            return false;
        }

        var finishedUpgrade = building.UpgradeEndAt > 0 && building.UpgradeEndAt <= UnixTime.Now ? 1 : 0;

        return building.Level + finishedUpgrade >= step;
    }

    private Task<bool> IsQuestCompletedAsync(long characterId, int questIndex)
    {
        return db.Set<CharacterQuest>()
            .AnyAsync(quest => quest.CharacterId == characterId
                && quest.QuestIndex == questIndex
                && quest.State == QuestState.Completed);
    }

    /// <summary>Pays the NeedType01..04 requirements of a step. Null when something is missing (nothing is spent then).</summary>
    public async Task<(List<_cost_info> Costs, List<_stack_item_info> Items)?> PayAsync(long characterId, CsvRow step)
    {
        var needs = Enumerable.Range(1, NeedCount)
            .Select(slot => (
                Type: step.Int($"NeedType0{slot}"),
                Id: step.Int($"NeedID0{slot}"),
                Count: step.Long($"NeedCount0{slot}")))
            .Where(need => need.Id > 0 && need.Count > 0)
            .ToList();

        var items = await inventory.ListAsync(characterId);

        foreach (var need in needs)
        {
            if (!await HasEnoughAsync(characterId, items, need.Type, need.Id, need.Count))
            {
                return null;
            }
        }

        var costs = new List<_cost_info>();
        var stacks = new List<_stack_item_info>();

        foreach (var need in needs)
        {
            if (need.Type == NeedTypeCost)
            {
                costs.Add((await inventory.AddCurrencyAsync(characterId, need.Id, -need.Count))!);
            }
            else if (need.Type == NeedTypeItem)
            {
                ConsumeItems(items, need.Id, (int)need.Count, stacks);
            }
        }

        return (costs, stacks);
    }

    private async Task<bool> HasEnoughAsync(long characterId, List<InventoryItem> items, int needType, int needId, long needCount)
    {
        if (needType == NeedTypeCost)
        {
            var currency = await inventory.CurrencyAsync(characterId, needId);
            return currency.Amount >= needCount;
        }

        if (needType == NeedTypeItem)
        {
            var owned = SpendableStacks(items, needId).Sum(item => (long)item.StackCount);
            return owned >= needCount;
        }

        return true;
    }

    private void ConsumeItems(List<InventoryItem> items, int itemId, int count, List<_stack_item_info> stacks)
    {
        var left = count;

        foreach (var item in SpendableStacks(items, itemId).ToList())
        {
            var taken = Math.Min(left, item.StackCount);
            inventory.Consume(item, taken);
            stacks.Add(InventoryService.Stack(item));

            left -= taken;
            if (left == 0)
            {
                break;
            }
        }
    }

    private static IEnumerable<InventoryItem> SpendableStacks(List<InventoryItem> items, int itemId) =>
        items.Where(item => item.ItemIndex == itemId && !item.IsEquipped && !item.IsLocked);

    public Task SaveAsync() => db.SaveChangesAsync();
}
