using Mistgate.Domain.Characters;
using Mistgate.Domain.Items;
using Mistgate.Game.Costs;
using Mistgate.GameData.Quests;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Quests;

/// <summary>
/// A finished quest's gold, currency and item rewards (the character's class entry of per-class items), added to the
/// character (saved by the caller). EXP is not here.
/// </summary>
internal static class QuestRewards
{
    public static (List<_cost_info> Costs, List<InventoryItem> Items) Grant(GameDbContext db, Character character, QuestDef quest)
    {
        var costs = new List<_cost_info>();

        if (quest.RewardGold > 0)
        {
            costs.Add(AddCurrency(character, MoneyId.Copper, quest.RewardGold));
        }

        if (quest.RewardCostId > 0 && quest.RewardCostCount > 0)
        {
            costs.Add(AddCurrency(character, quest.RewardCostId, quest.RewardCostCount));
        }

        var items = quest.RewardItems
            .Where(reward => reward.ItemFor(character.ClassId) > 0)
            .Select(reward => new InventoryItem
            {
                CharacterId = character.Id,
                ItemIndex = reward.ItemFor(character.ClassId),
                StackCount = Math.Max(1, reward.Count),
            })
            .ToList();
        db.Items.AddRange(items);

        return (costs, items);
    }

    private static _cost_info AddCurrency(Character character, int costType, long amount)
    {
        var currency = character.Currencies.FirstOrDefault(row => row.CostSubType == costType);
        if (currency is null)
        {
            currency = new CharacterCurrency { CharacterId = character.Id, CostSubType = costType };
            character.Currencies.Add(currency);
        }

        currency.Amount += amount;

        return new _cost_info { CostSubType = costType, CurrentValue = currency.Amount };
    }
}
