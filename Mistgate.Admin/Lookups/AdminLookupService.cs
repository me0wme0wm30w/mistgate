namespace Mistgate.Admin.Lookups;

/// <summary>
/// Names for the panel: item search for gift mail (by name or id), the character currencies, and the names of items,
/// currencies, stages and monsters shown next to their ids.
/// </summary>
public sealed class AdminLookupService(AdminNameIndex names)
{
    public const int MaxResults = 50;

    /// <summary>
    /// Items whose name contains <paramref name="query"/> (any case) or whose id it is: the exact id first, then names
    /// starting with the query, then the other matches, shortest names first.
    /// </summary>
    public IReadOnlyList<AdminItemOption> SearchItems(string? query, int limit)
    {
        var text = (query ?? "").Trim();
        if (text.Length == 0)
        {
            return [];
        }

        var exact = int.TryParse(text, out var itemId) && names.Item(itemId) is { } byId ? byId : null;

        var byName = names.Items
            .Where(item => item.Name.Contains(text, StringComparison.OrdinalIgnoreCase) && item != exact)
            .OrderByDescending(item => item.Name.StartsWith(text, StringComparison.OrdinalIgnoreCase))
            .ThenBy(item => item.Name.Length)
            .ThenBy(item => item.ItemId);

        return (exact is null ? byName : byName.Prepend(exact))
            .Take(Math.Clamp(limit, 1, MaxResults))
            .ToList();
    }

    public IReadOnlyList<AdminCurrencyOption> Currencies() => names.Currencies;

    public string ItemName(int itemId) => names.ItemName(itemId);

    public string CurrencyName(int costSubType) => names.CurrencyName(costSubType);

    public string StageName(int stageId) => names.StageName(stageId);

    public string MonsterName(int monsterId) => names.MonsterName(monsterId);

    public string ClassName(int classId) => names.ClassName(classId);
}
