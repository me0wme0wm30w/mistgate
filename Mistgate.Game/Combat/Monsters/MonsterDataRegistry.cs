using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.Extensions.Logging;
using Mistgate.Game.Combat.Spawning;
using Mistgate.GameData;

namespace Mistgate.Game.Combat.Monsters;

/// <summary>
/// Static monster data: MONSTER / MONSTER_1..3 templates (attacks resolved against SKILL_ATTACK) and spawn points per
/// stage. Spawns come from GameData/spawns/*.json when a stage has any (<see cref="SpawnFileLoader"/>), else from the
/// quest tables (<see cref="QuestSpawnGenerator"/>).
/// </summary>
public sealed class MonsterDataRegistry(GameTables data, ILogger<MonsterDataRegistry> log)
{
    private static readonly string[] MonsterTables = ["MONSTER", "MONSTER_1", "MONSTER_2", "MONSTER_3"];

    private const int HpPhaseCount = 4;
    private const float DefaultAttackRange = 250;
    private const float DefaultWalkSpeed = 120;
    private const float DefaultRunSpeed = 350;
    private const float DefaultActivityDelayMin = 8;
    private const float DefaultActivityDelayMax = 20;
    private const float DefaultBodyClearSeconds = 3f;
    private const float DefaultImpactSeconds = 0.4f;
    private const float MaxImpactSeconds = 3f;
    private const float DefaultAnimationSeconds = 1.5f;

    private readonly ConcurrentDictionary<int, MonsterTemplate?> _templates = new();
    private readonly object _gate = new();
    private IReadOnlyDictionary<int, IReadOnlyList<MonsterSpawnPoint>>? _spawns;

    /// <summary>Every spawn point (all stages).</summary>
    public IEnumerable<MonsterSpawnPoint> AllSpawns
    {
        get
        {
            SpawnsFor(0);

            return _spawns!.Values.SelectMany(points => points);
        }
    }

    public CsvRow? Row(int monsterId)
    {
        foreach (var table in MonsterTables)
        {
            if (data.Table(table).Find("MonsterId", monsterId) is { } row)
            {
                return row;
            }
        }

        return null;
    }

    public MonsterTemplate? Template(int monsterId) =>
        _templates.GetOrAdd(monsterId, id => Row(id) is { } row ? Build(row) : null);

    public IReadOnlyList<MonsterSpawnPoint> SpawnsFor(int stageId)
    {
        if (_spawns is null)
        {
            lock (_gate)
            {
                _spawns ??= BuildSpawns();
            }
        }

        return _spawns.GetValueOrDefault(stageId) ?? [];
    }

    public static int[] Ints(string text, bool keepZero = false)
    {
        var parts = text.Trim('(', ')', ' ').Split(',', StringSplitOptions.RemoveEmptyEntries);

        return parts
            .Select(ParseIntOrZero)
            .Where(value => keepZero || value > 0)
            .ToArray();
    }

    private static int ParseIntOrZero(string text) =>
        int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;

    private MonsterTemplate Build(CsvRow row)
    {
        var attackRange = PositiveOr(row.Float("AttackRange"), DefaultAttackRange);
        var bodyClear = row.Float("BodyCleartime");

        int[][] Rates(string prefix) =>
            Enumerable.Range(0, HpPhaseCount).Select(phase => Ints(row[$"{prefix}{phase}"], keepZero: true)).ToArray();

        return new MonsterTemplate(
            row.Int("MonsterId"),
            Math.Max(1, row.Int("Level")),
            Math.Max(1, row.Int("MonGrade")),
            Math.Max(1, row.Int("MaxHP")),
            row.Int("PhysicalAttack"),
            row.Int("MagicAttack"),
            Math.Max(0, row.Int("PhysicalDefense")),
            Math.Max(0, row.Int("MagicDefense")),
            row.Int("Accuracy"),
            row.Int("Dodge"),
            row.Int("Critical"),
            row.Int("AvoidCritical"),
            row.Int("CriticalOutcome"),
            row.Int("AtkAllDamage"),
            row.Int("DefAllDamage"),
            row.Int("MonAttackDamage"),
            row.Int("MonDefense"),
            row.Int("DefCriticalOutcome"),
            row.Int("SkillDamage"),
            row.Int("DefSkillDamage"),
            row.Long("Exp"),
            row.Int("DropItemId"),
            row.Int("FSMIndex"),
            PositiveOr(row.Float("WalkSpeed"), DefaultWalkSpeed),
            PositiveOr(row.Float("RunSpeed"), DefaultRunSpeed),
            row.Float("ViewRange"),
            row.Float("ActivityRange"),
            PositiveOr(row.Float("ActivityDelayMinSec"), DefaultActivityDelayMin),
            PositiveOr(row.Float("ActivityDelayMaxSec"), DefaultActivityDelayMax),
            attackRange,
            row.Float("LongAttackRange"),
            Math.Max(0, row.Float("AttackDelayMin")),
            Math.Max(0, row.Float("AttackDelayMax")),
            Math.Max(1, row.Int("NormalAttackCntMin")),
            Math.Max(1, row.Int("NormalAttackCntMax")),
            Attacks(row["MonNormalAttack"], attackRange, false),
            Attacks(row["MonAttack"], attackRange, true),
            Rates("AttackRate_"),
            Attacks(row["MonNormalLongAttack"], attackRange, false),
            Attacks(row["LongMonAttack"], attackRange, true),
            Rates("LongAttackRate_"),
            bodyClear > 0 ? bodyClear : DefaultBodyClearSeconds)
        {
            Radius = PositiveOr(row.Float("ServerCapsuleRadius"), row.Float("CapsuleRadius")) * PositiveOr(row.Float("MonScale"), 1),
        };
    }

    private static float PositiveOr(float value, float fallback) => value > 0 ? value : fallback;

    private MonsterAttack[] Attacks(string list, float defaultRange, bool skills) =>
        Ints(list).Select(id => Attack(id, defaultRange, skills)).ToArray();

    private MonsterAttack Attack(int attackId, float defaultRange, bool isSkill)
    {
        var row = data.Table("SKILL_ATTACK").Find("AttackId", attackId);

        var impact = row?.Vector("ImpactTime") is [> 0 and var first, ..]
            ? Math.Min(first, MaxImpactSeconds)
            : DefaultImpactSeconds;
        var animation = row?.Float("AniTime") is > 0 and var aniTime ? aniTime : DefaultAnimationSeconds;
        var reach = row?.Float("AttackDistanceMax") is > 0 and var distance ? distance : defaultRange;

        return new MonsterAttack(attackId, SkillDamage.FromAttack(row, isSkill), impact, animation, reach);
    }

    private IReadOnlyDictionary<int, IReadOnlyList<MonsterSpawnPoint>> BuildSpawns()
    {
        var files = SpawnFileLoader.Load(data.TablesDir, log)
            .Where(point => Template(point.MonsterId) is not null)
            .ToList();
        var fileStages = files.Select(point => point.StageId).ToHashSet();

        var generated = new QuestSpawnGenerator(data, Template)
            .Generate()
            .Where(point => !fileStages.Contains(point.StageId))
            .ToList();

        var result = files
            .Concat(generated)
            .GroupBy(point => point.StageId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<MonsterSpawnPoint>)group.ToList());

        log.LogInformation(
            "monsters: {Generated} generated + {Files} file spawn points on {Stages} stages",
            generated.Count,
            files.Count,
            result.Count);

        return result;
    }
}
