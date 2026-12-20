using System.Globalization;
using System.Text.RegularExpressions;
using Mistgate.Game.Combat.Monsters;
using Mistgate.GameData;
using Mistgate.GameData.Quests;

namespace Mistgate.Game.Combat.Spawning;

/// <summary>
/// Generates field spawns for the story from the quest tables, since the client ships no open-world spawn list
/// (STAGE_MON_GEN only holds event gens without coordinates):
///  - every kill row (<see cref="QuestMission.IsKillType"/>; Parameter1 = count) spawns
///    max(count, 3) + 2 (cap 8; bosses 1) monsters within ~800 units of MissionCoordinate on MissionStageId, keeping Z.
///    The monster: MissionTarget for plain kills; for group kills a MONSTER with GroupId == MissionTarget, for
///    grade kills one with MonGrade == MissionTarget, for stage kills any field monster - picked as the
///    candidate whose Level is closest to the row's QuestLevel and whose id is closest to the monsters the quests of that
///    stage already use (story monsters are numbered per area);
///  - StartScript "MONSTERSHOW &lt;id&gt; &lt;a&gt; &lt;b&gt; (x,y,z,yaw)" of a step whose id is a field MONSTER (not a client-side
///    MONSTER_PHASING one) spawns that monster at exactly that spot on the step's MissionStageId.
/// Coordinates are parsed like <see cref="QuestTable.Coordinate"/> (rows use both "X=" and "x=").
/// </summary>
public sealed partial class QuestSpawnGenerator(GameTables data, Func<int, MonsterTemplate?> template)
{
    private static readonly string[] MonsterTables = ["MONSTER", "MONSTER_1", "MONSTER_2", "MONSTER_3"];

    private const float KillSpawnRadius = 800;
    private const int MinKillCount = 3;
    private const int ExtraKillSpawns = 2;
    private const int MaxKillSpawns = 8;
    private const int FieldBossGrade = 4;
    private const int CandidatesTried = 16;
    private const int AreaIdSpan = 1000;
    private const float DedupCellSize = 500;

    private readonly Dictionary<(TargetKind Kind, int Target, int Stage, int Level), MonsterTemplate?> _picked = new();

    private enum TargetKind
    {
        Group = 1,
        Grade = 2,
        Stage = 3,
    }

    private sealed record Row(
        string Source,
        int Stage,
        int Type,
        int Target,
        int Count,
        int Level,
        (float X, float Y, float Z)? At,
        string StartScript);

    private sealed record Candidate(int MonsterId, int GroupId, int Grade, int Level);

    public List<MonsterSpawnPoint> Generate()
    {
        var byKey = new Dictionary<(int Stage, int Monster, int Cx, int Cy), MonsterSpawnPoint>();
        var rows = LoadRows();
        var stageMonsters = StageMonsterHints(rows);
        var candidates = Candidates();

        foreach (var row in rows)
        {
            AddKillSpawn(byKey, row, candidates, stageMonsters);
            AddMonsterShowSpawns(byKey, row);
        }

        return byKey.Values.ToList();
    }

    /// <summary>"(X=-9910.0,Y=3610.0,Z=4350.0)" -> (x, y, z); null for (0,0,0) / unparsable.</summary>
    public static (float X, float Y, float Z)? Coordinate(string text)
    {
        var (x, y, z) = QuestTable.Coordinate(text);

        return x == 0 && y == 0 && z == 0 ? null : (x, y, z);
    }

    /// <summary>Monsters each stage's quests already name (plain kill targets + MONSTERSHOW): the area's id range.</summary>
    private static Dictionary<int, HashSet<int>> StageMonsterHints(List<Row> rows)
    {
        var stageMonsters = new Dictionary<int, HashSet<int>>();

        void Hint(int stage, int monsterId)
        {
            if (!stageMonsters.TryGetValue(stage, out var monsters))
            {
                stageMonsters[stage] = monsters = [];
            }

            monsters.Add(monsterId);
        }

        foreach (var row in rows)
        {
            var isDirectKill = QuestMission.IsKillType((QuestMissionType)row.Type) && !Indirect(row.Type);
            if (isDirectKill && row.Target > 0)
            {
                Hint(row.Stage, row.Target);
            }

            foreach (Match match in MonsterShowRegex().Matches(row.StartScript))
            {
                Hint(row.Stage, int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture));
            }
        }

        return stageMonsters;
    }

    private void AddKillSpawn(
        Dictionary<(int Stage, int Monster, int Cx, int Cy), MonsterSpawnPoint> byKey,
        Row row,
        List<Candidate> candidates,
        Dictionary<int, HashSet<int>> stageMonsters)
    {
        if (!QuestMission.IsKillType((QuestMissionType)row.Type) || row.At is not { } at)
        {
            return;
        }

        if (Resolve(row, candidates, stageMonsters) is not { } monster)
        {
            return;
        }

        var count = monster.Grade >= FieldBossGrade
            ? 1
            : Math.Min(MaxKillSpawns, Math.Max(row.Count, MinKillCount) + ExtraKillSpawns);
        var spawn = new MonsterSpawnPoint(
            row.Stage,
            monster.MonsterId,
            at.X,
            at.Y,
            at.Z,
            KillSpawnRadius,
            count,
            RespawnFor(monster),
            row.Source);

        Add(byKey, spawn);
    }

    private void AddMonsterShowSpawns(Dictionary<(int Stage, int Monster, int Cx, int Cy), MonsterSpawnPoint> byKey, Row row)
    {
        foreach (Match match in MonsterShowRegex().Matches(row.StartScript))
        {
            var monsterId = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            if (template(monsterId) is not { } shown)
            {
                continue;
            }

            var values = match.Groups[2].Value.Split(',').Select(ParseFloatOrZero).ToArray();
            if (values.Length < 3)
            {
                continue;
            }

            var spawn = new MonsterSpawnPoint(
                row.Stage,
                shown.MonsterId,
                values[0],
                values[1],
                values[2],
                0,
                1,
                RespawnFor(shown),
                row.Source + " MONSTERSHOW",
                values.Length > 3 ? values[3] : null);

            Add(byKey, spawn);
        }
    }

    private static float ParseFloatOrZero(string text) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0;

    /// <summary>Kill rows whose MissionTarget is not a MONSTER id.</summary>
    private static bool Indirect(int type)
    {
        var missionType = (QuestMissionType)type;

        return QuestMission.IsGroupKillType(missionType)
               || QuestMission.IsGradeKillType(missionType)
               || QuestMission.IsStageKillType(missionType);
    }

    private MonsterTemplate? Resolve(Row row, List<Candidate> all, Dictionary<int, HashSet<int>> stageMonsters)
    {
        if (!Indirect(row.Type))
        {
            return template(row.Target);
        }

        var missionType = (QuestMissionType)row.Type;
        var kind = QuestMission.IsGroupKillType(missionType) ? TargetKind.Group
            : QuestMission.IsGradeKillType(missionType) ? TargetKind.Grade
            : TargetKind.Stage;
        var key = (kind, kind == TargetKind.Stage ? 0 : row.Target, row.Stage, row.Level);

        if (_picked.TryGetValue(key, out var cached))
        {
            return cached;
        }

        return _picked[key] = Pick(row, kind, all, stageMonsters);
    }

    private MonsterTemplate? Pick(Row row, TargetKind kind, List<Candidate> all, Dictionary<int, HashSet<int>> stageMonsters)
    {
        var pool = kind switch
        {
            TargetKind.Group => all.Where(candidate => candidate.GroupId == row.Target),
            TargetKind.Grade => all.Where(candidate => candidate.Grade == row.Target),
            _ => all.Where(candidate => candidate.Grade < FieldBossGrade),
        };
        var hints = (stageMonsters.GetValueOrDefault(row.Stage) ?? []).Order().ToArray();

        return pool
            .OrderBy(candidate => DistanceToHints(hints, candidate.MonsterId) / AreaIdSpan)
            .ThenBy(candidate => row.Level > 0 ? Math.Abs(candidate.Level - row.Level) : 0)
            .ThenBy(candidate => candidate.MonsterId)
            .Take(CandidatesTried)
            .Select(candidate => template(candidate.MonsterId))
            .FirstOrDefault(monster => monster is not null);
    }

    /// <summary>Id distance to the nearest hinted monster of the stage (0 without hints).</summary>
    private static long DistanceToHints(int[] sortedHints, int monsterId)
    {
        if (sortedHints.Length == 0)
        {
            return 0;
        }

        var index = Array.BinarySearch(sortedHints, monsterId);
        if (index >= 0)
        {
            return 0;
        }

        index = ~index;
        var distance = long.MaxValue;

        if (index < sortedHints.Length)
        {
            distance = Math.Min(distance, (long)sortedHints[index] - monsterId);
        }

        if (index > 0)
        {
            distance = Math.Min(distance, (long)monsterId - sortedHints[index - 1]);
        }

        return distance;
    }

    private List<Candidate> Candidates()
    {
        var candidates = new List<Candidate>();

        foreach (var name in MonsterTables)
        {
            foreach (var monster in data.Table(name).Rows)
            {
                if (monster.Int("MonsterId") <= 0 || monster.Int("MaxHP") <= 0)
                {
                    continue;
                }

                candidates.Add(new Candidate(
                    monster.Int("MonsterId"),
                    monster.Int("GroupId"),
                    Math.Max(1, monster.Int("MonGrade")),
                    Math.Max(1, monster.Int("Level"))));
            }
        }

        return candidates;
    }

    /// <summary>Kill/script rows of every QUEST_* table (story QUEST_0xx/1xx and QUEST_MISSION/REQUEST/RELATION...).</summary>
    private List<Row> LoadRows()
    {
        var result = new List<Row>();
        var names = Directory.Exists(data.TablesDir)
            ? Directory.GetFiles(data.TablesDir, "QUEST_*.csv").Select(Path.GetFileNameWithoutExtension).OfType<string>()
            : [];

        foreach (var name in names)
        {
            var table = data.Table(name);
            if (!table.Columns.Contains("MissionType") || !table.Columns.Contains("MissionStageId"))
            {
                continue;
            }

            var hasScript = table.Columns.Contains("StartScript");
            var hasLevel = table.Columns.Contains("QuestLevel");

            foreach (var row in table.Rows)
            {
                var stage = row.Int("MissionStageId");
                if (stage <= 0)
                {
                    continue;
                }

                result.Add(new Row(
                    name,
                    stage,
                    row.Int("MissionType"),
                    row.Int("MissionTarget"),
                    row.Int("Parameter1"),
                    hasLevel ? row.Int("QuestLevel") : 0,
                    Coordinate(row["MissionCoordinate"]),
                    hasScript ? row["StartScript"] : ""));
            }
        }

        return result;
    }

    private static void Add(Dictionary<(int, int, int, int), MonsterSpawnPoint> byKey, MonsterSpawnPoint point)
    {
        var cellX = (int)MathF.Floor(point.X / DedupCellSize);
        var cellY = (int)MathF.Floor(point.Y / DedupCellSize);

        byKey.TryAdd((point.StageId, point.MonsterId, cellX, cellY), point);
    }

    private static TimeSpan RespawnFor(MonsterTemplate monster)
    {
        var seconds = monster.Grade >= FieldBossGrade ? 300
            : monster.Grade >= 3 ? 60
            : 10;

        return TimeSpan.FromSeconds(seconds);
    }

    [GeneratedRegex(@"MONSTERSHOW\s+(\d+)\s+-?\d+\s+-?\d+\s+\(([-\d.,\s]+)\)")]
    private static partial Regex MonsterShowRegex();
}
