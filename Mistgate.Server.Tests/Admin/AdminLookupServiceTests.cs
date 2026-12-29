using Mistgate.Admin.Lookups;
using Mistgate.Game.Costs;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Admin;

/// <summary>Names from the game tables for the panel: item search by name or id, currencies, unknown ids.</summary>
public sealed class AdminLookupServiceTests
{
    private readonly AdminLookupService _lookup = new(new AdminNameIndex(TestServer.Data));

    [GameDataFact]
    public void Items_are_found_by_name_with_names_starting_with_the_query_first()
    {
        var found = _lookup.SearchItems("iron sword", 10);

        Assert.NotEmpty(found);
        Assert.All(found, item => Assert.Contains("iron sword", item.Name, StringComparison.OrdinalIgnoreCase));
        Assert.StartsWith("Iron Sword", found[0].Name);
        Assert.Empty(_lookup.SearchItems("   ", 10));
    }

    [GameDataFact]
    public void An_item_id_finds_that_item_first()
    {
        var sword = _lookup.SearchItems("iron sword", 1)[0];

        Assert.Equal(sword.ItemId, _lookup.SearchItems(sword.ItemId.ToString(), 5)[0].ItemId);
        Assert.Equal(sword.Name, _lookup.ItemName(sword.ItemId));
    }

    [GameDataFact]
    public void Character_currencies_have_names_and_unknown_ids_get_a_plain_label()
    {
        Assert.Contains(_lookup.Currencies(), currency => currency.CostSubType == MoneyId.Copper && currency.Name.Length > 0);
        Assert.Equal("Item -1", _lookup.ItemName(-1));
        Assert.Equal("Stage -1", _lookup.StageName(-1));
    }

    [GameDataFact]
    public void Classes_have_their_names_and_unknown_ones_a_plain_label()
    {
        Assert.Equal("Warrior", _lookup.ClassName(1));
        Assert.Equal("Class 99", _lookup.ClassName(99));
    }
}
