using Mistgate.Domain.Growth;
using Mistgate.Domain.Items;
using Mistgate.Game.Achievements;
using Mistgate.Game.Growth;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Items.Crafting;

/// <summary>
/// Material composition (ITEM_MATERIAL_COMPOSE by MainType/SubType/Tier of the materials): consume MaterialCount items,
/// roll SuccessRate / GreatSuccessRate (out of 10000), reward from the class's ITEM_MATERIAL_COMPOSE_LIST, fail points per
/// ITEM_MATERIAL_COMPOSE_POINT (<see cref="GrowthKind.ComposeFail"/>). Each composition counts on the composition
/// play-data counter by the materials' main and sub type (spirit stones).
/// </summary>
public sealed class ComposeService(ItemOpsService itemOps, GrowthService growth, PlayDataService playData)
{
    public const int RateScale = 10000;

    private const int OutcomeFail = 0;
    private const int OutcomeSuccess = 1;
    private const int OutcomeGreatSuccess = 2;

    /// <summary>Highest class id with its own reward list column.</summary>
    private const int MaxClassColumn = 8;

    public CsvRow? Recipe(CsvRow definition)
    {
        var recipes = itemOps.Table("ITEM_MATERIAL_COMPOSE").Rows;
        var mainType = definition.Int("MainType");
        var subType = definition.Int("SubType");

        bool SameType(CsvRow recipe) => recipe.Int("MainType") == mainType && recipe.Int("SubType") == subType;

        return recipes.FirstOrDefault(recipe => SameType(recipe) && recipe.Int("Tier") == definition.Int("Tier"))
            ?? recipes.FirstOrDefault(SameType);
    }

    /// <summary>Grant one reward from an ITEM_MATERIAL_COMPOSE_LIST list.</summary>
    public async Task<_simple_item_info?> RewardAsync(long characterId, int listId, ItemChanges changes)
    {
        var candidates = itemOps.Table("ITEM_MATERIAL_COMPOSE_LIST").Where("ComposeListID", listId).ToList();
        if (candidates.Count == 0)
        {
            return null;
        }

        var reward = candidates[Math.Max(0, ItemOpsService.Pick(candidates, row => row.Int("RewardRate")))];
        var count = Math.Max(1, reward.Int("RewardItemCount"));

        var item = await itemOps.GiveItemAsync(characterId, reward.Int("RewardItemID"), count, changes);

        return item is null ? null : new _simple_item_info { Itemindex = item.ItemIndex, Itemcount = count };
    }

    public async Task<(int Result, _compose_result_data? Data)> ComposeAsync(
        long characterId,
        int classId,
        IList<_stack_item_info> materials,
        ItemChanges changes)
    {
        if (materials.Count == 0)
        {
            return (ItemOpsService.ErrMaterial, null);
        }

        var firstMaterial = await itemOps.FindAsync(characterId, materials[0].Itemuid);
        var definition = firstMaterial is null ? null : itemOps.Def(firstMaterial.ItemIndex);
        var recipe = definition is null ? null : Recipe(definition);

        if (firstMaterial is null || recipe is null)
        {
            return (ItemOpsService.ErrNotFound, null);
        }

        var needed = Math.Max(1, recipe.Int("MaterialCount"));
        var uids = materials.Select(material => (material.Itemuid, Math.Max(1, material.Itemcount))).ToList();

        if (uids.Sum(entry => entry.Item2) < needed)
        {
            return (ItemOpsService.ErrMaterial, null);
        }

        var cost = ItemOpsService.Cost(recipe, "ComposeCostType", "ComposeCostValue");

        var chargeResult = await itemOps.ChargeAsync(characterId, changes, costs: cost, uids: uids);
        if (chargeResult != ItemOpsService.Ok)
        {
            return (chargeResult, null);
        }

        var outcome = RollOutcome(recipe);
        var composed = PlayDataEvents.MaterialsComposed(definition!.Int("MainType"), definition.Int("SubType"));
        await playData.TrackAsync(null, characterId, composed);
        var listId = RewardListId(recipe, outcome, classId);
        var reward = await RewardAsync(characterId, listId, changes);

        var result = new _compose_result_data
        {
            CompseResult = outcome,
            CompseItemData = reward ?? new _simple_item_info(),
        };

        if (outcome == OutcomeFail)
        {
            await AddFailPointsAsync(characterId, firstMaterial, recipe, result);
        }

        return (ItemOpsService.Ok, result);
    }

    /// <summary>
    /// Points needed to claim a fail-point reward: ITEM_MATERIAL_COMPOSE.FailPointReward of that type, else 100.
    /// </summary>
    public CsvRow? PointRecipe(int failType)
    {
        return itemOps.Table("ITEM_MATERIAL_COMPOSE").Rows.FirstOrDefault(recipe => recipe.Int("FailPointType") == failType);
    }

    public Task SaveAsync() => itemOps.SaveAsync();

    private static int RollOutcome(CsvRow recipe)
    {
        var roll = Random.Shared.Next(RateScale);
        var greatRate = recipe.Int("GreatSuccessRate");
        var successRate = recipe.Int("SuccessRate");

        if (roll < greatRate)
        {
            return OutcomeGreatSuccess;
        }

        return roll < greatRate + successRate ? OutcomeSuccess : OutcomeFail;
    }

    /// <summary>The class's reward list for the outcome, falling back to the first class's list.</summary>
    private static int RewardListId(CsvRow recipe, int outcome, int classId)
    {
        var column = outcome switch
        {
            OutcomeGreatSuccess => "GreatSuccessComposeListID",
            OutcomeSuccess => "SuccessComposeListID",
            _ => "FailComposeListID",
        };

        var listId = recipe.Int($"{column}{Math.Clamp(classId, 1, MaxClassColumn)}");

        return listId != 0 ? listId : recipe.Int($"{column}1");
    }

    private async Task AddFailPointsAsync(
        long characterId,
        InventoryItem material,
        CsvRow recipe,
        _compose_result_data result)
    {
        var pointRow = itemOps.Table("ITEM_MATERIAL_COMPOSE_POINT").Rows
            .FirstOrDefault(row => itemOps.Matches(material, row.Int("ItemUseId")));

        var failType = pointRow?.Int("FailPointType") ?? recipe.Int("FailPointType");
        var points = pointRow?.Int("FailPoint") ?? 0;

        if (failType <= 0 || points <= 0)
        {
            return;
        }

        var failProgress = await growth.GetAsync(characterId, GrowthKind.ComposeFail, failType);
        failProgress.Exp += points;

        result.AddFailPoint = points;
        result.CurrentFailData = new _compose_fail_data
        {
            FailPointType = failType,
            CorrentFailPoint = (int)failProgress.Exp,
        };
    }
}
