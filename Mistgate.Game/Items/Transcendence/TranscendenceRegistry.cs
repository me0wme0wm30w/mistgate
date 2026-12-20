using Mistgate.GameData;

namespace Mistgate.Game.Items.Transcendence;

/// <summary>
/// The special enhancement steps (ITEM_TRANSCENDENCE_DEFINE) by trance group (ITEM.TranceGroup), read once. The last
/// listed step of a group is its maximum.
/// </summary>
public sealed class TranscendenceRegistry(GameTables data)
{
    private const int CostCount = 2;
    private const int FailRewardCount = 4;

    private readonly Lazy<Dictionary<(int Group, int Step), TranscendenceStep>> _steps = new(() => Load(data));

    /// <summary>The step that takes an item of <paramref name="group"/> to <paramref name="step"/>; null past the max.</summary>
    public TranscendenceStep? Step(int group, int step) => _steps.Value.GetValueOrDefault((group, step));

    public int MaxStep(int group)
    {
        var steps = _steps.Value.Keys.Where(key => key.Group == group).Select(key => key.Step).ToList();

        return steps.Count == 0 ? 0 : steps.Max();
    }

    private static Dictionary<(int Group, int Step), TranscendenceStep> Load(GameTables data)
    {
        return data.Table("ITEM_TRANSCENDENCE_DEFINE").Rows
            .Select(Step)
            .GroupBy(step => (step.Group, step.Step))
            .ToDictionary(group => group.Key, group => group.First());
    }

    private static TranscendenceStep Step(CsvRow row)
    {
        var costs = Enumerable.Range(1, CostCount)
            .Select(cost => (Type: row.Int($"ReqCostType{cost}"), Amount: row.Long($"ReqCostValue{cost}")))
            .Where(cost => cost.Type > 0 && cost.Amount > 0)
            .ToList();

        var failRewards = Enumerable.Range(1, FailRewardCount)
            .Select(reward => new TranscendenceFailReward(
                row.Int($"TranceFailItemID{reward}"),
                row.Int($"TranceFailItemRatio{reward}"),
                row.Int($"TranceFailItemCntMin{reward}"),
                row.Int($"TranceFailItemCntMax{reward}")))
            .Where(reward => reward.ItemId > 0 && reward.Rate > 0 && reward.Max > 0)
            .ToList();

        return new TranscendenceStep(
            row.Int("TranceGroup"),
            row.Int("TranceStep"),
            row.Int("TranceEffectValue"),
            costs,
            row.Int("ReqItemUseId"),
            row.Int("ReqItemValue"),
            row.Int("ChooseItemUseId"),
            row.Int("ChooseItemValue"),
            row.Int("ChooseItemAddRatioPer"),
            row.Int("TranceSuccessRatio"),
            row.Int("TranceDestroyRatio"),
            failRewards);
    }
}
