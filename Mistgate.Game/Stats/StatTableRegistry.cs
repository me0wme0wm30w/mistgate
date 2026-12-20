using System.Collections.Concurrent;
using Mistgate.GameData;

namespace Mistgate.Game.Stats;

/// <summary>
/// Indexed views of the stat tables used by <c>CharacterStatsService</c>: LEVEL (base stats + ReqExp per class/level),
/// CLASS (caps, ignored stats), STATUS_CALCULATE / STATUS_LIMIT (how raw Add/Ratio sums become final values),
/// COMBATPOINT (combat point weight per stat and class), item ITEM_ATTRIBUTE / ITEM_SMELTING_ATTRIBUTE /
/// ITEM_EQUIP_REFINE_ATTRIBUTE, CHARACTER_FORCE_LEVEL, CHARACTER_MASTERY, SKILL and SKILL_PASSIVE_BATTLEPOINT.
/// </summary>
public sealed class StatTableRegistry(GameTables data)
{
    /// <summary>LEVEL.RowId packs the class and the level: class * 1000 + level.</summary>
    private const int LevelRowClassFactor = 1000;
    private const int DefaultMaxLevel = 210;
    private const int BaseAttributeCount = 7;
    private const int SmeltingAttributeCount = 7;
    private const int RefineAttributeCount = 6;
    private const int ForceAttributeCount = 4;

    /// <summary>COMBATPOINT: the per-class weight columns follow the first two columns, one per class.</summary>
    private const int CombatPointLeadingColumns = 2;
    private const int CombatPointClassColumns = 8;

    /// <summary>STATUS_CALCULATE CalculateType whose final value is Add * (1 + Ratio / 10000).</summary>
    private const int CalculateTypeRatio = 1;

    public GameTables Data => data;

    /// <summary>STATUS_CALCULATE row: CalculateType 1 = final = Add * (1 + Ratio[RatioId] / 10000).</summary>
    public sealed record CalcRule(int StatusId, int CalculateType, int RatioId, long Min, long Max);

    /// <summary>LEVEL column -> STATUS id it contributes to.</summary>
    public static readonly IReadOnlyList<(string Column, int StatusId)> LevelColumns = StatTableColumns.Level;

    /// <summary>CLASS column -> STATUS id (class-wide constants on top of LEVEL).</summary>
    public static readonly IReadOnlyList<(string Column, int StatusId)> ClassColumns = StatTableColumns.Class;

    private readonly ConcurrentDictionary<string, long[]> _smelting = new();
    private readonly ConcurrentDictionary<string, ILookup<string, CsvRow>> _lookups = new();
    private Dictionary<string, CsvRow>? _smeltIndex;
    private Dictionary<(int, int), CsvRow>? _refineIndex;
    private Dictionary<(int, int), CsvRow>? _forceIndex;
    private Dictionary<(int, int, int), CsvRow>? _masteryIndex;
    private Dictionary<(int, int), long>? _passiveBattlePoints;
    private IReadOnlyDictionary<int, CalcRule>? _calc;
    private IReadOnlyDictionary<int, (long Min, long Max)>? _limits;
    private Dictionary<int, long[]>? _combatPointWeights;
    private HashSet<int>? _folded;

    public CsvRow? LevelRow(int classId, int level)
    {
        int rowId = classId * LevelRowClassFactor + Math.Max(1, level);

        return data.Table("LEVEL").Find("RowId", rowId);
    }

    public CsvRow? ClassRow(int classId) => data.Table("CLASS").Find("ClassId", classId);

    public CsvRow? ItemDef(int itemIndex) => data.Table("ITEM").Find("ItemId", itemIndex);

    public CsvRow? ItemAttribute(int itemIndex) => data.Table("ITEM_ATTRIBUTE").Find("ItemId", itemIndex);

    public CsvRow? SkillRow(int skillId) => data.Table("SKILL").Find("SkillId", skillId);

    /// <summary>Highest reachable level: CLASS.MaxLevel (210).</summary>
    public int MaxLevel(int classId)
    {
        return ClassRow(classId)?.Int("MaxLevel") is > 0 and var maxLevel ? maxLevel : DefaultMaxLevel;
    }

    /// <summary>
    /// Exp needed to go from <paramref name="level"/> to the next one (LEVEL.ReqExp; exp is counted per level).
    /// </summary>
    public long RequiredExp(int classId, int level)
    {
        return LevelRow(classId, level)?.Long("ReqExp") is > 0 and var requiredExp ? requiredExp : long.MaxValue;
    }

    /// <summary>CLASS.IgnoreStatus: stats the class never uses (e.g. magic attack for warriors).</summary>
    public IReadOnlyList<int> IgnoredStatus(int classId)
    {
        return ClassRow(classId) is { } classRow ? Ids(classRow["IgnoreStatus"]) : [];
    }

    public IReadOnlyDictionary<int, CalcRule> Calc => _calc ??= BuildCalcRules();

    public IReadOnlyDictionary<int, (long Min, long Max)> Limits => _limits ??= BuildLimits();

    /// <summary>Ratio stats folded into an Add stat by STATUS_CALCULATE (not reported on their own).</summary>
    public IReadOnlySet<int> FoldedRatios => _folded ??= BuildFoldedRatios();

    /// <summary>
    /// COMBATPOINT weight (x10000) of one point of a final stat for a class (class columns 1..8 in table order).
    /// </summary>
    public long CombatPointWeight(int statusId, int classId)
    {
        _combatPointWeights ??= BuildCombatPointWeights();

        if (!_combatPointWeights.TryGetValue(statusId, out var weights))
        {
            return 0;
        }

        return classId >= 1 && classId <= weights.Length ? weights[classId - 1] : 0;
    }

    /// <summary>ITEM_ATTRIBUTE Attribute1..7 (type, value) of an item definition.</summary>
    public static IReadOnlyList<(int Type, long Value)> BaseAttributes(CsvRow attributeRow)
    {
        return Enumerable.Range(1, BaseAttributeCount)
            .Select(n => (attributeRow.Int($"Attribute{n}Type"), attributeRow.Long($"Attribute{n}Value")))
            .ToList();
    }

    /// <summary>
    /// ITEM_SMELTING_ATTRIBUTE Attribute1..7 bonus for an item definition at a smelting (enhance) count; positional
    /// to ITEM_ATTRIBUTE.
    /// </summary>
    public long[] SmeltingBonus(CsvRow definition, int count)
    {
        if (count <= 0)
        {
            return [];
        }

        var key = SmeltKey(
            definition.Int("ClassId"),
            definition.Int("Grade"),
            definition.Int("Tier"),
            definition.Int("MainType"),
            definition.Int("SubType"),
            definition.Int("SmeltingType"),
            count);

        return _smelting.GetOrAdd(key, LoadSmeltingBonus);
    }

    /// <summary>
    /// ITEM_EQUIP_REFINE_ATTRIBUTE Attribute1..6 bonus for a refine group/step; positional to ITEM_ATTRIBUTE.
    /// </summary>
    public long[] RefineBonus(int group, int step)
    {
        if (group <= 0 || step <= 0)
        {
            return [];
        }

        _refineIndex ??= IndexFirst(
            "ITEM_EQUIP_REFINE_ATTRIBUTE",
            row => (row.Int("RefineGroup"), row.Int("RefineStep")));

        if (!_refineIndex.TryGetValue((group, step), out var refineRow))
        {
            return [];
        }

        return Enumerable.Range(1, RefineAttributeCount)
            .Select(n => refineRow.Long($"Attribute{n}Value"))
            .ToArray();
    }

    /// <summary>
    /// CHARACTER_FORCE_LEVEL ForceReward_Attribute01..04 of a force panel at a level (values are cumulative).
    /// </summary>
    public IReadOnlyList<(int Type, long Value)> ForceAttributes(int panelId, int level)
    {
        _forceIndex ??= IndexFirst(
            "CHARACTER_FORCE_LEVEL",
            row => (row.Int("ForcePanelID"), row.Int("ForcePanelLevel")));

        if (!_forceIndex.TryGetValue((panelId, level), out var forceRow))
        {
            return [];
        }

        return Enumerable.Range(1, ForceAttributeCount)
            .Select(n => (
                forceRow.Int($"ForceReward_Attribute{n:00}Type"),
                forceRow.Long($"ForceReward_Attribute{n:00}Value")))
            .ToList();
    }

    /// <summary>CHARACTER_MASTERY Status1/2 of a class mastery slot at a count (values are cumulative).</summary>
    public IReadOnlyList<(int Type, long Value)> MasteryAttributes(int classId, int slot, int count)
    {
        if (count <= 0)
        {
            return [];
        }

        _masteryIndex ??= IndexFirst(
            "CHARACTER_MASTERY",
            row => (row.Int("ClassId"), row.Int("SlotNumber"), row.Int("MasteryCount")));

        if (!_masteryIndex.TryGetValue((classId, slot, count), out var masteryRow))
        {
            return [];
        }

        return
        [
            (masteryRow.Int("Status1Type"), masteryRow.Long("Status1Value")),
            (masteryRow.Int("Status2Type"), masteryRow.Long("Status2Value")),
        ];
    }

    /// <summary>SKILL.CombatPoint + LevelUpCombatPoint per level above 1.</summary>
    public long SkillCombatPoint(int skillId, int level)
    {
        if (SkillRow(skillId) is not { } skillRow)
        {
            return 0;
        }

        return skillRow.Long("CombatPoint") + skillRow.Long("LevelUpCombatPoint") * Math.Max(0, level - 1);
    }

    /// <summary>SKILL_PASSIVE_BATTLEPOINT of a passive at a level (highest defined level not above it).</summary>
    public long PassiveBattlePoint(int passiveId, int level)
    {
        _passiveBattlePoints ??= data.Table("SKILL_PASSIVE_BATTLEPOINT").Rows
            .GroupBy(row => (row.Int("PassiveId"), row.Int("PassiveLv")))
            .ToDictionary(group => group.Key, group => group.First().Long("BattlePoint"));

        for (var candidateLevel = Math.Max(1, level); candidateLevel >= 1; candidateLevel--)
        {
            if (_passiveBattlePoints.TryGetValue((passiveId, candidateLevel), out var battlePoint))
            {
                return battlePoint;
            }
        }

        return 0;
    }

    /// <summary>
    /// Rows of <paramref name="table"/> whose columns equal the given values (indexed per column set on first use).
    /// </summary>
    public IEnumerable<CsvRow> Match(string table, params (string Column, long Value)[] keys)
    {
        var columns = keys.Select(key => key.Column).ToArray();
        var lookup = _lookups.GetOrAdd(
            table + "|" + string.Join(",", columns),
            _ => data.Table(table).Rows.ToLookup(row => string.Join(",", columns.Select(column => row.Long(column)))));

        return lookup[string.Join(",", keys.Select(key => key.Value))];
    }

    public CsvRow? First(string table, params (string Column, long Value)[] keys) => Match(table, keys).FirstOrDefault();

    /// <summary>
    /// (type, value) pairs of numbered columns, e.g. Pairs(row, "Status{0:00}_Id", "Status{0:00}_Value", 4).
    /// </summary>
    public static IEnumerable<(int Type, long Value)> Pairs(
        CsvRow? row,
        string typeFormat,
        string valueFormat,
        int count,
        int first = 1)
    {
        if (row is null)
        {
            yield break;
        }

        for (var n = first; n < first + count; n++)
        {
            int type = row.Int(string.Format(typeFormat, n));
            long value = row.Long(string.Format(valueFormat, n));

            if (type > 0 && value != 0)
            {
                yield return (type, value);
            }
        }
    }

    public CsvTable Table(string name) => data.Table(name);

    public CsvRow? PassiveRow(int passiveId) => data.Table("SKILL_PASSIVE").Find("PassiveId", passiveId);

    /// <summary>"(a,b,c)" id vector parsed to ints (zeros dropped).</summary>
    public static int[] IdList(string vector) => Ids(vector);

    private static int[] Ids(string vector)
    {
        return vector
            .Trim('(', ')')
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => int.TryParse(part, out var id) ? id : 0)
            .Where(id => id > 0)
            .ToArray();
    }

    private Dictionary<TKey, CsvRow> IndexFirst<TKey>(string table, Func<CsvRow, TKey> keyOf)
        where TKey : notnull
    {
        return data.Table(table).Rows
            .GroupBy(keyOf)
            .ToDictionary(group => group.Key, group => group.First());
    }

    private IReadOnlyDictionary<int, CalcRule> BuildCalcRules()
    {
        return data.Table("STATUS_CALCULATE").Rows
            .Select(row => new CalcRule(
                row.Int("StatusID"),
                row.Int("CalculateType"),
                row.Int("ColletStatus2"),
                row.Long("ResultMIN"),
                row.Long("ResultMAX")))
            .Where(rule => rule.StatusId > 0)
            .GroupBy(rule => rule.StatusId)
            .ToDictionary(group => group.Key, group => group.First());
    }

    private IReadOnlyDictionary<int, (long Min, long Max)> BuildLimits()
    {
        return data.Table("STATUS_LIMIT").Rows
            .GroupBy(row => row.Int("StatusID"))
            .ToDictionary(group => group.Key, group => (group.First().Long("LimitMIN"), group.First().Long("LimitMAX")));
    }

    private HashSet<int> BuildFoldedRatios()
    {
        return Calc.Values
            .Where(rule => rule.CalculateType == CalculateTypeRatio && rule.RatioId > 0 && rule.RatioId != rule.StatusId)
            .Select(rule => rule.RatioId)
            .ToHashSet();
    }

    private Dictionary<int, long[]> BuildCombatPointWeights()
    {
        var table = data.Table("COMBATPOINT");
        var classColumns = table.Columns
            .Skip(CombatPointLeadingColumns)
            .Take(CombatPointClassColumns)
            .ToArray();

        return table.Rows
            .Where(row => row.Int("CalculateType") == 0)
            .GroupBy(row => row.Int("CommonId"))
            .ToDictionary(group => group.Key, group => classColumns.Select(column => group.First().Long(column)).ToArray());
    }

    private long[] LoadSmeltingBonus(string key)
    {
        _smeltIndex ??= IndexFirst("ITEM_SMELTING_ATTRIBUTE", SmeltRowKey);

        if (!_smeltIndex.TryGetValue(key, out var smeltRow))
        {
            return [];
        }

        return Enumerable.Range(1, SmeltingAttributeCount)
            .Select(n => smeltRow.Long($"Attribute{n}Value"))
            .ToArray();
    }

    private static string SmeltRowKey(CsvRow row)
    {
        return SmeltKey(
            row.Int("Class"),
            row.Int("Grade"),
            row.Int("Tier"),
            row.Int("MainType"),
            row.Int("SubType"),
            row.Int("SmeltingType"),
            row.Int("SmeltingCount"));
    }

    private static string SmeltKey(params int[] parts) => string.Join(",", parts);
}
