using Mistgate.Domain.Items;
using Mistgate.Protocol;

namespace Mistgate.Game.Items;

/// <summary>
/// What an item operation changed: consumed stacks, currency balances and newly granted items
/// (see <see cref="ItemOpsService"/>).
/// </summary>
public sealed class ItemChanges
{
    /// <summary>Stacks after consumption (count 0 = item deleted).</summary>
    public List<_stack_item_info> Stacks { get; } = [];

    /// <summary>Currency balances after the change.</summary>
    public List<_cost_info> Costs { get; } = [];

    /// <summary>Currency spent, per cost type (for used-cost replies).</summary>
    public Dictionary<int, long> Spent { get; } = [];

    /// <summary>Items created or increased (view them after SaveAsync so they carry a uid).</summary>
    public List<InventoryItem> Granted { get; } = [];

    /// <summary>uids of items removed completely.</summary>
    public List<ulong> Deleted { get; } = [];

    public void AddCost(_cost_info? cost)
    {
        if (cost is null)
        {
            return;
        }

        Costs.RemoveAll(existing => existing.CostSubType == cost.CostSubType);
        Costs.Add(cost);
    }

    public void AddStack(InventoryItem item)
    {
        var itemUid = (ulong)item.Id;

        Stacks.RemoveAll(stack => stack.Itemuid == itemUid);
        Stacks.Add(InventoryService.Stack(item));

        if (item.StackCount <= 0 && !Deleted.Contains(itemUid))
        {
            Deleted.Add(itemUid);
        }
    }

    public List<_used_cost_info> Used()
    {
        return Costs
            .Select(cost => new _used_cost_info
            {
                CostType = cost.CostSubType,
                CurrentValue = cost.CurrentValue,
                ChangeValue = -Spent.GetValueOrDefault(cost.CostSubType),
            })
            .ToList();
    }
}
