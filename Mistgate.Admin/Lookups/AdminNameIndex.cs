using System.Collections.Frozen;
using System.Text.RegularExpressions;
using Mistgate.GameData;

namespace Mistgate.Admin.Lookups;

/// <summary>
/// English names of game things from the operator's game tables (items, character currencies, stages, monsters, classes),
/// read once on first use. Ids without a name get a plain label ("Item 123").
/// </summary>
public sealed partial class AdminNameIndex
{
    /// <summary>MONEY.OwnerType of the currencies a character owns (the others belong to clans).</summary>
    private const int CharacterOwned = 1;

    private readonly Lazy<FrozenDictionary<int, AdminItemOption>> _items;
    private readonly Lazy<FrozenDictionary<int, string>> _stages;
    private readonly Lazy<FrozenDictionary<int, string>> _monsters;
    private readonly Lazy<FrozenDictionary<int, string>> _classes;
    private readonly Lazy<IReadOnlyList<AdminCurrencyOption>> _currencies;

    public AdminNameIndex(GameTables tables)
    {
        var strings = new Lazy<FrozenDictionary<int, string>>(() => ReadStrings(tables));

        _items = new(() => ReadItems(tables, strings.Value));
        _stages = new(() => ReadNames(tables.Table("STAGE"), "StageID", "StageNameSID", strings.Value));
        _monsters = new(() => ReadNames(tables.Table("MONSTER"), "MonsterId", "NameSid", strings.Value));
        _classes = new(() => ReadNames(tables.Table("CLASS_CREATE"), "ClassId", "ClassNameID", strings.Value));
        _currencies = new(() => ReadCurrencies(tables, strings.Value));
    }

    public IEnumerable<AdminItemOption> Items => _items.Value.Values;

    public IReadOnlyList<AdminCurrencyOption> Currencies => _currencies.Value;

    public AdminItemOption? Item(int itemId) => _items.Value.GetValueOrDefault(itemId);

    public string ItemName(int itemId) => Item(itemId)?.Name ?? $"Item {itemId}";

    public string CurrencyName(int costSubType) =>
        Currencies.FirstOrDefault(currency => currency.CostSubType == costSubType)?.Name ?? $"Currency {costSubType}";

    public string StageName(int stageId) => _stages.Value.GetValueOrDefault(stageId) ?? $"Stage {stageId}";

    public string MonsterName(int monsterId) => _monsters.Value.GetValueOrDefault(monsterId) ?? $"Monster {monsterId}";

    public string ClassName(int classId) => _classes.Value.GetValueOrDefault(classId) ?? $"Class {classId}";

    private static FrozenDictionary<int, string> ReadStrings(GameTables tables) =>
        tables.Table("STRING_TEMPLATE_ENG").Rows
            .Select(row => (Id: row.Int("StringId"), Text: Markup().Replace(row["ENG"], "").Trim()))
            .Where(entry => entry.Text.Length > 0)
            .DistinctBy(entry => entry.Id)
            .ToFrozenDictionary(entry => entry.Id, entry => entry.Text);

    private static FrozenDictionary<int, AdminItemOption> ReadItems(GameTables tables, FrozenDictionary<int, string> strings) =>
        tables.Table("ITEM").Rows
            .Select(row => new AdminItemOption(
                row.Int("ItemId"),
                strings.GetValueOrDefault(row.Int("NameSid")) ?? $"Item {row.Int("ItemId")}",
                row.Int("Grade"),
                row.Int("Stackable") != 0))
            .DistinctBy(item => item.ItemId)
            .ToFrozenDictionary(item => item.ItemId);

    private static FrozenDictionary<int, string> ReadNames(
        CsvTable table,
        string idColumn,
        string nameColumn,
        FrozenDictionary<int, string> strings) =>
        table.Rows
            .Select(row => (Id: row.Int(idColumn), Name: strings.GetValueOrDefault(row.Int(nameColumn))))
            .Where(entry => entry.Name is not null)
            .DistinctBy(entry => entry.Id)
            .ToFrozenDictionary(entry => entry.Id, entry => entry.Name!);

    private static List<AdminCurrencyOption> ReadCurrencies(GameTables tables, FrozenDictionary<int, string> strings) =>
        tables.Table("MONEY").Rows
            .Where(row => row.Int("OwnerType") == CharacterOwned)
            .Select(row => new AdminCurrencyOption(
                row.Int("MoneyId"),
                strings.GetValueOrDefault(row.Int("NameSid")) ?? $"Currency {row.Int("MoneyId")}"))
            .OrderBy(currency => currency.CostSubType)
            .ToList();

    /// <summary>Colour tags inside table texts ("&lt;F6E0A3FF&gt;name&lt;/&gt;").</summary>
    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Markup();
}
