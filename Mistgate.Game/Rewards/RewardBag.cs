using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Protocol;

namespace Mistgate.Game.Rewards;

/// <summary>
/// Collects everything one request changed (currencies, granted items, consumed stacks) so the handler can fill
/// whichever response lists it has. Item views need ids: build them after <see cref="RewardService.SaveAsync"/>.
/// </summary>
public sealed class RewardBag
{
    /// <summary>Latest balance per currency touched (spent or granted).</summary>
    public Dictionary<int, _cost_info> Costs { get; } = new();

    /// <summary>Items created or whose stack grew.</summary>
    public List<InventoryItem> Items { get; } = [];

    /// <summary>Items whose stack shrank / were deleted (count 0).</summary>
    public List<InventoryItem> Consumed { get; } = [];

    /// <summary>Granted items as (index, count).</summary>
    public List<_simple_item_info> Granted { get; } = [];

    /// <summary>
    /// Granted items that did not fit in the bag and were sent by system mail (SYSTEM_DATA.Mail_Inven_Full_System).
    /// </summary>
    public List<_simple_item_info> Mailed { get; } = [];

    /// <summary>Granted currencies as (type, amount).</summary>
    public List<_reward_cost_info> GrantedCosts { get; } = [];

    public IEnumerable<_cost_info> CostInfos => Costs.Values;

    /// <summary>Granted currencies as balance infos (reward cost lists that use the balance form).</summary>
    public IEnumerable<_cost_info> GrantedCostBalances => GrantedCosts.Select(BalanceOf);

    public IEnumerable<_character_inven_item> ItemViews
    {
        get
        {
            return Items
                .Where(item => item.StackCount > 0)
                .Select(InventoryService.View);
        }
    }

    public IEnumerable<_stack_item_info> StackViews => Consumed.Select(InventoryService.Stack);

    public _stack_item_info? FirstStack => Consumed.Count > 0 ? InventoryService.Stack(Consumed[0]) : null;

    public _cost_info? FirstCost => Costs.Values.FirstOrDefault();

    public void Cost(_cost_info cost) => Costs[cost.CostSubType] = cost;

    public void AddItem(InventoryItem item)
    {
        if (!Items.Contains(item))
        {
            Items.Add(item);
        }
    }

    public void AddConsumed(InventoryItem item)
    {
        if (!Consumed.Contains(item))
        {
            Consumed.Add(item);
        }
    }

    private _cost_info BalanceOf(_reward_cost_info granted)
    {
        return Costs.GetValueOrDefault(granted.CostType)
            ?? new _cost_info { CostSubType = granted.CostType, CurrentValue = granted.Value };
    }
}
