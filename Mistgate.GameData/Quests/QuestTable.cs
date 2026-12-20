using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace Mistgate.GameData.Quests;

/// <summary>
/// The main story line: every QUEST_0xx table of the live data, in QuestId order (chapters are contiguous id ranges).
/// The next step of a quest is the next id in this chain. Side quests (QUEST_1xx), the mission board (QUEST_MISSION) and
/// the Mystery (relation) quests of QUEST_RELATION and the request quests of QUEST_REQUEST are quests too.
/// </summary>
public sealed class QuestTable
{
    public const int MainQuestType = 1;

    public const int SubQuestType = 2;

    /// <summary>Mystery (relation) quests: one quest per RelationId, its steps the rows in RelationQuestStep order.</summary>
    public const int RelationQuestType = 5;

    /// <summary>
    /// Request quests (QUEST_REQUEST): one single-mission quest per RequestId. The play-data counters that name a
    /// request quest ("designated quest complete") key it with this quest type.
    /// </summary>
    public const int RequestQuestType = 6;

    private readonly int[] _chain;

    public IReadOnlyDictionary<int, QuestDef> ById { get; }

    public QuestTable(GameTables data, ILogger<QuestTable> log)
    {
        var main = Load(data, "QUEST_0*.csv", MainQuestType);
        var subQuests = Load(data, "QUEST_1*.csv", SubQuestType);
        var missions = LoadMissions(data);
        var relations = LoadRelations(data);
        var requests = LoadRequests(data);
        var mainIds = main.Select(quest => quest.QuestId).ToHashSet();

        var sideQuests = subQuests.Where(quest => !mainIds.Contains(quest.QuestId));
        var missionQuests = missions.Where(quest => !mainIds.Contains(quest.QuestId));

        ById = main
            .Concat(sideQuests)
            .Concat(missionQuests)
            .Concat(relations.Where(quest => !mainIds.Contains(quest.QuestId)))
            .Concat(requests.Where(quest => !mainIds.Contains(quest.QuestId)))
            .GroupBy(quest => quest.QuestId)
            .ToDictionary(group => group.Key, group => group.First());

        _chain = main.Select(quest => quest.QuestId).Distinct().Order().ToArray();

        log.LogInformation("quests: {Count} main story steps ({First}..{Last}), {Sub} side quest steps",
            _chain.Length, _chain.FirstOrDefault(), _chain.LastOrDefault(), ById.Count - _chain.Length);
    }

    /// <summary>
    /// "(X=1.0,Y=2.0,Z=3.0)" or "(x=1, y=2, z=3)" -> floats (0 when absent). Shared with the spawn generators.
    /// </summary>
    public static (float X, float Y, float Z) Coordinate(string text)
    {
        return (Axis(text, "X"), Axis(text, "Y"), Axis(text, "Z"));
    }

    public QuestDef? Get(int id) => ById.GetValueOrDefault(id);

    /// <summary>Next main story step (null for side quests and the end of the story).</summary>
    public QuestDef? Next(int id)
    {
        if (Get(id) is { QuestType: not MainQuestType })
        {
            return null;
        }

        var position = Array.BinarySearch(_chain, id);
        if (position < 0)
        {
            position = ~position - 1;
        }

        return position + 1 < _chain.Length ? ById[_chain[position + 1]] : null;
    }

    private static float Axis(string text, string axis)
    {
        // Rows use both "X=" and "x=".
        var match = Regex.Match(text, @"\b" + axis + @"\s*=\s*(-?[0-9.]+)", RegexOptions.IgnoreCase);

        return match.Success ? float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) : 0f;
    }

    /// <summary>Script cells hold "0" (or nothing) when a row has no script.</summary>
    private static bool HasScript(string script) => !string.IsNullOrWhiteSpace(script) && script.Trim() != "0";

    /// <summary>
    /// QUEST_MISSION: the mission board (accepted and turned in as sub quests); one row = one single-mission quest
    /// keyed by MissionId. Story rows of type CompleteQuestCount point at them.
    /// </summary>
    private static List<QuestDef> LoadMissions(GameTables data)
    {
        var defs = new List<QuestDef>();
        foreach (var row in data.Table("QUEST_MISSION").Rows)
        {
            var id = row.Int("MissionId");
            if (id <= 0)
            {
                continue;
            }

            var mission = ReadMission(row, hasScripts: false);
            QuestRewardItem[] rewardItems =
            [
                QuestRewardItem.From(row, "RewardItemId01", "RewardItemCount01"),
                QuestRewardItem.From(row, "RewardItemId02", "RewardItemCount02"),
            ];

            defs.Add(new QuestDef(
                id,
                row.Int("StepNo"),
                mission.MissionType,
                mission.MissionTarget,
                new List<QuestMission> { mission },
                mission.MissionStageId,
                row.Long("RewardEXP"),
                row.Long("RewardGOLD"),
                row.Int("RewardGoodsType"),
                row.Long("RewardGoodsCount"),
                rewardItems.Where(item => !item.IsEmpty).ToArray(),
                SubQuestType));
        }

        return defs;
    }

    /// <summary>
    /// QUEST_RELATION: every RelationId is one quest (the index the quest is accepted, tracked and finished under) whose
    /// rows, in RelationQuestStep order, are its steps; the rewards are those of its reward rows.
    /// </summary>
    private static List<QuestDef> LoadRelations(GameTables data)
    {
        return data.Table("QUEST_RELATION").Rows
            .Where(row => row.Int("RelationId") > 0)
            .GroupBy(row => row.Int("RelationId"))
            .Select(group => Relation(group.Key, group.OrderBy(row => row.Int("RelationQuestStep")).ToList()))
            .ToList();
    }

    private static QuestDef Relation(int relationId, List<CsvRow> steps)
    {
        var missions = steps.Select(row => ReadMission(row, hasScripts: true)).ToList();
        var goods = steps.FirstOrDefault(row => row.Int("RewardGoodsType") > 0);
        var rewardItems = steps
            .SelectMany(row => new[]
            {
                QuestRewardItem.From(row, "RewardItemId01", "RewardItemCount01"),
                QuestRewardItem.From(row, "RewardItemId02", "RewardItemCount02"),
            })
            .Where(item => !item.IsEmpty)
            .ToArray();

        return new QuestDef(
            relationId,
            1,
            missions[0].MissionType,
            missions[0].MissionTarget,
            missions,
            missions[0].MissionStageId,
            steps.Sum(row => row.Long("RewardEXP")),
            steps.Sum(row => row.Long("RewardGOLD")),
            goods?.Int("RewardGoodsType") ?? 0,
            goods?.Long("RewardGoodsCount") ?? 0,
            rewardItems,
            RelationQuestType);
    }

    /// <summary>
    /// QUEST_REQUEST: every row is one request quest keyed by RequestId, with a single mission counted on
    /// RequestStageId / RequestCoordinate and its own rewards (per-class reward items).
    /// </summary>
    private static List<QuestDef> LoadRequests(GameTables data)
    {
        return data.Table("QUEST_REQUEST").Rows
            .Where(row => row.Int("RequestId") > 0)
            .Select(Request)
            .ToList();
    }

    private static QuestDef Request(CsvRow row)
    {
        var mission = ReadMission(row, hasScripts: false, "RequestStageId", "RequestCoordinate");
        QuestRewardItem[] rewardItems =
        [
            QuestRewardItem.From(row, "RewardItemId01", "RewardItemCount01"),
            QuestRewardItem.From(row, "RewardItemId02", "RewardItemCount02"),
        ];

        return new QuestDef(
            row.Int("RequestId"),
            row.Int("StepNo"),
            mission.MissionType,
            mission.MissionTarget,
            new List<QuestMission> { mission },
            mission.MissionStageId,
            row.Long("RewardEXP"),
            row.Long("RewardGOLD"),
            row.Int("RewardGoodsType"),
            row.Long("RewardGoodsCount"),
            rewardItems.Where(item => !item.IsEmpty).ToArray(),
            RequestQuestType);
    }

    /// <summary>
    /// Parse quest tables: each row with a QuestId starts a step, QuestId-0 rows add missions to the previous step.
    /// </summary>
    private static List<QuestDef> Load(GameTables data, string pattern, int questType)
    {
        var defs = new List<QuestDef>();
        var rows = Directory.GetFiles(data.TablesDir, pattern)
            .OrderBy(file => file)
            .SelectMany(file => CsvTable.Load(file).Rows);

        foreach (var row in rows)
        {
            var id = row.Int("QuestId");
            var mission = ReadMission(row, hasScripts: true);

            if (id == 0)
            {
                if (defs.Count > 0)
                {
                    ((List<QuestMission>)defs[^1].Missions).Add(mission);
                }

                continue;
            }

            QuestRewardItem[] rewardItems =
            [
                QuestRewardItem.From(row, "RewardItem01Id", "RewardItem01Count"),
                QuestRewardItem.From(row, "RewardItem02Id", "RewardItem02Count"),
            ];

            defs.Add(new QuestDef(
                id,
                row.Int("StepNo"),
                mission.MissionType,
                mission.MissionTarget,
                new List<QuestMission> { mission },
                mission.MissionStageId,
                row.Long("RewardExp"),
                row.Long("RewardGOLD"),
                row.Int("RewardCostId"),
                row.Long("RewardCostCount"),
                rewardItems.Where(item => !item.IsEmpty).ToArray(),
                questType));
        }

        return defs;
    }

    private static QuestMission ReadMission(
        CsvRow row,
        bool hasScripts,
        string stageColumn = "MissionStageId",
        string coordinateColumn = "MissionCoordinate")
    {
        var (x, y, z) = Coordinate(row[coordinateColumn]);

        return new QuestMission(
            (QuestMissionType)row.Int("MissionType"),
            row.Int("MissionTarget"),
            Math.Max(1, row.Int("Parameter1")),
            row.Int(stageColumn),
            x,
            y,
            z,
            row.Int("Parameter2"),
            hasScripts && HasScript(row["StartScript"]),
            hasScripts && HasScript(row["EndScript"]));
    }
}
