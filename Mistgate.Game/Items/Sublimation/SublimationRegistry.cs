using Mistgate.GameData;

namespace Mistgate.Game.Items.Sublimation;

/// <summary>
/// The Altar of Sublimation tables, read once: recipes (ITEM_LOFTY_MATERIAL), reward groups (ITEM_LOFTY_REWARD), the
/// success rate each material adds by its special enhancement step (ITEM_LOFTY_PROBABILITY) and which reward a material
/// favours (ITEM_LOFTY_MATCHING: material use id -> reward use id).
/// </summary>
public sealed class SublimationRegistry(GameTables data)
{
    private const int SlotCount = 3;
    private const int CostCount = 2;

    /// <summary>LoftyCostType of a currency cost (LoftyCostId = money id).</summary>
    private const int CurrencyCostType = 1;

    private readonly Lazy<Dictionary<int, SublimationRecipe>> _recipes = new(() => LoadRecipes(data));
    private readonly Lazy<ILookup<int, SublimationReward>> _rewards = new(() => LoadRewards(data));
    private readonly Lazy<Dictionary<int, int>> _matches = new(() => LoadMatches(data));

    public SublimationRecipe? Recipe(int loftyId) => _recipes.Value.GetValueOrDefault(loftyId);

    public IReadOnlyList<SublimationReward> Rewards(int rewardGroup) => _rewards.Value[rewardGroup].ToList();

    /// <summary>The reward use id a material (by its use id) favours, 0 when none.</summary>
    public int MatchedReward(int materialUseId) => _matches.Value.GetValueOrDefault(materialUseId);

    /// <summary>
    /// The success rate (out of 100000) one material adds: the ITEM_LOFTY_PROBABILITY row of its grade, tier, type and
    /// special enhancement step (the highest listed step at or below it).
    /// </summary>
    public int MaterialRate(CsvRow definition, int tranceStep)
    {
        var rates = data.Table("ITEM_LOFTY_PROBABILITY").Rows
            .Where(row => row.Int("MaterialGrade") == definition.Int("Grade")
                && row.Int("MaterialTier") == definition.Int("Tier")
                && row.Int("MaterialMainType") == definition.Int("MainType")
                && row.Int("MaterialSubType") == definition.Int("SubType")
                && row.Int("TranceStep") <= tranceStep)
            .OrderByDescending(row => row.Int("TranceStep"));

        return rates.FirstOrDefault()?.Int("IndividualSuccessProbability") ?? 0;
    }

    private static Dictionary<int, SublimationRecipe> LoadRecipes(GameTables data)
    {
        return data.Table("ITEM_LOFTY_MATERIAL").Rows
            .Select(Recipe)
            .GroupBy(recipe => recipe.LoftyId)
            .ToDictionary(group => group.Key, group => group.First());
    }

    private static SublimationRecipe Recipe(CsvRow row)
    {
        var slots = Enumerable.Range(1, SlotCount)
            .Select(slot => new SublimationSlot(
                row.Int($"MaterialGrade{slot}"),
                row.Int($"MaterialTier{slot}"),
                row.Int($"MaterialMainType{slot}"),
                Ids(row[$"MaterialSubType{slot}"])))
            .ToList();

        var costs = Enumerable.Range(1, CostCount)
            .Where(cost => row.Int($"LoftyCostType{cost}") == CurrencyCostType)
            .Select(cost => (Type: row.Int($"LoftyCostId{cost}"), Amount: row.Long($"LoftyCostValue{cost}")))
            .Where(cost => cost.Type > 0 && cost.Amount > 0)
            .ToList();

        var items = Enumerable.Range(1, CostCount)
            .Select(cost => (Id: row.Int($"LoftyItemUseId{cost}"), Count: row.Long($"LoftyItemUseIdCount{cost}")))
            .Where(item => item.Id > 0 && item.Count > 0)
            .ToList();

        return new SublimationRecipe(
            row.Int("LoftyId"),
            slots,
            costs,
            items,
            row.Int("GreateSuccessProbability"),
            row.Int("XDracoProbability"),
            row.Int("LoftyRewardGroupId"),
            Ids(row["PossibleStageId"]));
    }

    private static ILookup<int, SublimationReward> LoadRewards(GameTables data)
    {
        return data.Table("ITEM_LOFTY_REWARD").Rows.ToLookup(
            row => row.Int("LoftyRewardGroupId"),
            row => new SublimationReward(
                row.Int("LoftyRewardUseId"),
                Math.Max(1, row.Int("LoftyRewardCount")),
                row.Long("NormalRewardProbability"),
                row.Long("SpecialRewardAddProbability")));
    }

    private static Dictionary<int, int> LoadMatches(GameTables data)
    {
        return data.Table("ITEM_LOFTY_MATCHING").Rows
            .Where(row => row.Int("MaterialItemUseId") > 0)
            .GroupBy(row => row.Int("MaterialItemUseId"))
            .ToDictionary(group => group.Key, group => group.First().Int("GetpossibilityItemUseId"));
    }

    private static List<int> Ids(string vector)
    {
        return vector
            .Trim('(', ')', ' ')
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => int.TryParse(part, out var id) ? id : 0)
            .Where(id => id > 0)
            .ToList();
    }
}
