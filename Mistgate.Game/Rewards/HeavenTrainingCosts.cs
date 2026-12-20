using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Rewards;

/// <summary>The costs a heaven training step pays: a level-up or grade upgrade, or an option change.</summary>
internal sealed class HeavenTrainingCosts(RewardService rewards)
{
    private const int MaterialSlots = 4;
    private const int OptionChangeCostSlots = 2;

    /// <summary>Pays the row's main cost and then each material; false when one is missing.</summary>
    public async Task<bool> PayAsync(long characterId, CsvRow row, RewardBag bag)
    {
        var costId = row.Long("HeavenTraining_NeedCostId");
        var costCount = row.Long("HeavenTraining_NeedCostCount");

        if (!await rewards.SpendAsync(characterId, costId, costCount, bag))
        {
            return false;
        }

        for (var n = 1; n <= MaterialSlots; n++)
        {
            var materialId = row.Long($"HeavenTraining_NeedUse0{n}Id");
            var materialCount = row.Long($"HeavenTraining_NeedItem0{n}Count");

            if (!await rewards.SpendAsync(characterId, materialId, materialCount, bag))
            {
                return false;
            }
        }

        return true;
    }

    public async Task<int> PayOptionChangeAsync(long characterId, CsvRow row, RewardBag bag)
    {
        for (var n = 1; n <= OptionChangeCostSlots; n++)
        {
            var costId = row.Long($"HeavenTraining_ChangeNeedCost0{n}Id");
            var costCount = row.Long($"HeavenTraining_ChangeNeedCost0{n}Count");

            if (!await rewards.SpendAsync(characterId, costId, costCount, bag))
            {
                return (int)PacketError.HeavenTrainingNotEnoughMoney;
            }
        }

        var itemId = row.Long("HeavenTraining_ChangeNeedItemUseId");
        var itemCount = row.Long("HeavenTraining_ChangeNeedItemCount");

        if (!await rewards.SpendAsync(characterId, itemId, itemCount, bag))
        {
            return (int)PacketError.HeavenTrainingNotEnoughMeterial;
        }

        return 0;
    }
}
