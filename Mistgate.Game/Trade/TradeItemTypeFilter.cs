using System.Text.RegularExpressions;
using Mistgate.GameData;

namespace Mistgate.Game.Trade;

/// <summary>
/// The item filter of a TRADE_MENU category, parsed from its ItemType column, e.g. "((MainType=3, SubType=(1,2)))".
/// A category without groups matches every item.
/// </summary>
internal sealed partial class TradeItemTypeFilter
{
    private readonly List<(int Main, HashSet<int> Subs)> _groups;

    private TradeItemTypeFilter(List<(int Main, HashSet<int> Subs)> groups)
    {
        _groups = groups;
    }

    public bool MatchesEverything => _groups.Count == 0;

    public static TradeItemTypeFilter Parse(string raw)
    {
        var groups = ItemTypeGroup()
            .Matches(raw)
            .Select(match => (int.Parse(match.Groups[1].Value), ParseSubTypes(match.Groups[2])))
            .ToList();

        return new TradeItemTypeFilter(groups);
    }

    /// <summary>True when the item's ITEM row falls in one of the groups (a group without sub types takes any sub type).</summary>
    public bool Matches(CsvRow itemRow)
    {
        var mainType = itemRow.Int("MainType");
        var subType = itemRow.Int("SubType");

        return _groups.Any(group => group.Main == mainType && (group.Subs.Count == 0 || group.Subs.Contains(subType)));
    }

    private static HashSet<int> ParseSubTypes(Group subTypes)
    {
        if (!subTypes.Success)
        {
            return [];
        }

        return subTypes.Value
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(int.Parse)
            .ToHashSet();
    }

    [GeneratedRegex(@"MainType=(\d+)(?:\s*,\s*SubType=\(([\d,\s]*)\))?")]
    private static partial Regex ItemTypeGroup();
}
