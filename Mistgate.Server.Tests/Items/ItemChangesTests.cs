using Mistgate.Domain.Items;
using Mistgate.Game.Costs;
using Mistgate.Game.Items;
using Mistgate.Protocol;
using Xunit;

namespace Mistgate.Server.Tests.Items;

/// <summary>ItemChanges: one balance per currency, one stack view per item, deleted uids and used-cost replies.</summary>
public sealed class ItemChangesTests
{
    private static _cost_info Balance(int costType, long value) => new() { CostSubType = costType, CurrentValue = value };

    [Fact]
    public void Balances_of_different_currencies_are_all_kept()
    {
        var changes = new ItemChanges();

        changes.AddCost(Balance(MoneyId.Copper, 100));
        changes.AddCost(Balance(MoneyId.Gold, 5));

        Assert.Equal(
            [(MoneyId.Copper, 100L), (MoneyId.Gold, 5L)],
            changes.Costs.Select(cost => (cost.CostSubType, cost.CurrentValue)));
    }

    [Fact]
    public void A_newer_balance_of_the_same_currency_replaces_the_older_one()
    {
        var changes = new ItemChanges();
        changes.AddCost(Balance(MoneyId.Copper, 100));

        changes.AddCost(Balance(MoneyId.Copper, 40));

        var copper = Assert.Single(changes.Costs);
        Assert.Equal(40, copper.CurrentValue);
    }

    [Fact]
    public void A_missing_balance_is_ignored()
    {
        var changes = new ItemChanges();

        changes.AddCost(null);

        Assert.Empty(changes.Costs);
    }

    [Fact]
    public void An_emptied_stack_is_listed_once_as_deleted()
    {
        var changes = new ItemChanges();
        var item = new InventoryItem { Id = 12, StackCount = 0 };

        changes.AddStack(item);
        changes.AddStack(item);

        Assert.Single(changes.Stacks);
        Assert.Equal([12ul], changes.Deleted);
    }

    [Fact]
    public void Used_costs_report_the_balance_and_the_amount_spent()
    {
        var changes = new ItemChanges();
        changes.AddCost(Balance(MoneyId.Copper, 40));
        changes.Spent[MoneyId.Copper] = 60;

        var used = Assert.Single(changes.Used());

        Assert.Equal((MoneyId.Copper, 40L, -60L), (used.CostType, used.CurrentValue, used.ChangeValue));
    }
}
