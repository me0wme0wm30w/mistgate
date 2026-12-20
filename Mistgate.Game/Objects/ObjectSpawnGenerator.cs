using System.Text.RegularExpressions;
using Mistgate.Game.Navigation;
using Mistgate.Game.Warp;
using Mistgate.GameData;
using Mistgate.GameData.Quests;

namespace Mistgate.Game.Objects;

/// <summary>
/// Object spawn lists are not in the client tables (they are server-only data), so stages get generated ones, from the
/// client tables only:
///  - STAGE.GatheringZone / MiningZone / SpiritZone (centre of the stage's gathering / mining / meditation area):
///    a ring of the region's OBJECT 3502RR&lt;kind&gt;&lt;grade&gt; nodes around each centre (RR = map region = first
///    digits of STAGE.NaviMeshId_Main, 101003010 -> 01): plants 2xx, ore 1xx + darksteel 9xx, energy (meditation
///    spots) 3xx, mostly common, some uncommon/rare;
///  - gather missions (QUEST_MISSION and QUEST_0xx/1xx object item rows: MissionTarget = OBJECT id) at their
///    MissionCoordinate.
/// Ground heights come from the navmesh when the stage has one.
/// </summary>
public sealed class ObjectSpawnGenerator(GameTables data, INavigation navigation)
{
    public const int GatherRespawnSeconds = 120, QuestRespawnSeconds = 30;

    private const int OreKind = 1;
    private const int PlantKind = 2;
    private const int EnergyKind = 3;
    private const int DarksteelKind = 9;

    /// <summary>Grades tried above the wanted one when a family lacks it (some regions start at rare).</summary>
    private const int GradeFallbacks = 5;

    /// <summary>Golden angle (radians): spreads nodes evenly on a deterministic ring.</summary>
    private const float GoldenAngle = 2.399963f;

    private const int RingFirstDistance = 400;
    private const int RingStep = 180;
    private const int YawStep = 47;

    private const int MaxQuestNodes = 5;
    private const float QuestRingRadius = 300;

    private const int FirstRegion = 1;
    private const int LastRegion = 12;

    /// <summary>Grade mix of one area: suffix (grade digit) per node.</summary>
    private static readonly int[] Mix = [1, 1, 1, 1, 2, 2, 3];

    private static readonly int[] EnergyMix = [1, 1, 1, 2];

    public List<ObjectSpawnPoint> Generate(int stageId, Func<int, WorldObjectDef?> findDef)
    {
        var result = new List<ObjectSpawnPoint>();
        if (data.Table("STAGE").Find("StageID", stageId) is not { } stage)
        {
            return result;
        }

        var region = RegionOf(stage);
        if (region > 0)
        {
            Area(result, stageId, stage["GatheringZone"], findDef, [Family(region, PlantKind)], Mix);
            int[] miningFamilies = [Family(region, OreKind), Family(region, DarksteelKind)];

            Area(result, stageId, stage["MiningZone"], findDef, miningFamilies, Mix);
            Area(result, stageId, stage["SpiritZone"], findDef, [Family(region, EnergyKind)], EnergyMix);
        }

        foreach (var row in GatherMissionRows())
        {
            AddQuestNodes(result, stageId, row, findDef);
        }

        return result;
    }

    /// <summary>
    /// Map region of a stage (01..12) from the navmesh id (fields share it per region), else the stage id.
    /// </summary>
    public static int RegionOf(CsvRow stage)
    {
        foreach (var id in (long[])[stage.Long("NaviMeshId_Main"), stage.Long("StageID")])
        {
            if (id >= 100_000_000 && id / 1_000_000 - 100 is >= FirstRegion and <= LastRegion and var region)
            {
                return (int)region;
            }
        }

        return 0;
    }

    /// <summary>
    /// OBJECT id prefix of a node family: 3502 RR K (K: 1 ore, 2 plant, 3 energy, 9 darksteel), grade digit appended by
    /// the caller.
    /// </summary>
    private static int Family(int region, int kind) => 3_502_000 + region * 10 + kind;

    /// <summary>
    /// Gather mission rows: the mission board's no-share object rows, and the story / side quest object item rows,
    /// which spawn the same way.
    /// </summary>
    private IEnumerable<CsvRow> GatherMissionRows()
    {
        var questFiles = Directory.Exists(data.TablesDir) ? Directory.GetFiles(data.TablesDir, "QUEST_*.csv") : [];

        var questRows = questFiles
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()
            .Where(name => name != "QUEST_MISSION" && Regex.IsMatch(name, @"^QUEST_\d+$"))
            .SelectMany(name => data.Table(name).Rows)
            .Where(row => (QuestMissionType)row.Int("MissionType")
                is QuestMissionType.ObjectQuestItemGet or QuestMissionType.ObjectQuestItemGetNoShare);

        var missionRows = data.Table("QUEST_MISSION").Rows
            .Where(row => row.Int("MissionType") == (int)QuestMissionType.ObjectQuestItemGetNoShare);

        return missionRows.Concat(questRows);
    }

    /// <summary>One node per required item (Parameter1, up to 5): the centre plus a ring around it.</summary>
    private void AddQuestNodes(List<ObjectSpawnPoint> into, int stageId, CsvRow row, Func<int, WorldObjectDef?> findDef)
    {
        var objectId = row.Int("MissionTarget");
        if (row.Int("MissionStageId") != stageId || findDef(objectId) is null)
        {
            return;
        }

        var (centreX, centreY, centreZ) = QuestTable.Coordinate(row["MissionCoordinate"]);
        if ((centreX, centreY, centreZ) == (0, 0, 0))
        {
            return;
        }

        var alreadyPlaced = into.Any(spawn => spawn.ObjectId == objectId
            && MathF.Abs(spawn.X - centreX) < 1
            && MathF.Abs(spawn.Y - centreY) < 1);
        if (alreadyPlaced)
        {
            return;
        }

        var nodes = Math.Clamp(row.Int("Parameter1"), 1, MaxQuestNodes);
        for (var node = 0; node < nodes; node++)
        {
            float x = centreX, y = centreY;
            if (node > 0)
            {
                var angle = 2 * MathF.PI * (node - 1) / Math.Max(1, nodes - 1);
                x += QuestRingRadius * MathF.Cos(angle);
                y += QuestRingRadius * MathF.Sin(angle);
            }

            var z = Ground(stageId, x, y, centreZ);
            into.Add(new ObjectSpawnPoint(stageId, objectId, x, y, z, 0, QuestRespawnSeconds, "quest"));
        }
    }

    private void Area(
        List<ObjectSpawnPoint> into,
        int stageId,
        string centre,
        Func<int, WorldObjectDef?> findDef,
        int[] families,
        int[] mix)
    {
        var centrePoint = WarpService.ParseXyz(centre);
        if (centrePoint is [0, 0, 0])
        {
            return;
        }

        var node = 0;
        foreach (var family in families)
        {
            for (var i = 0; i < mix.Length; i++, node++)
            {
                var objectId = ExistingGrade(family, mix[i], findDef);
                if (objectId == 0)
                {
                    continue;
                }

                // Deterministic ring: nodes keep their place across restarts.
                var angle = node * GoldenAngle;
                var distance = RingFirstDistance + RingStep * node;
                var x = centrePoint[0] + MathF.Cos(angle) * distance;
                var y = centrePoint[1] + MathF.Sin(angle) * distance;

                var offTheGround = navigation.HasTerrain(stageId)
                    && navigation.GroundZ(stageId, x, y, centrePoint[2]) is null;
                if (offTheGround)
                {
                    continue;
                }

                var z = Ground(stageId, x, y, centrePoint[2]);
                var yaw = (node * YawStep) % 360;

                into.Add(new ObjectSpawnPoint(stageId, objectId, x, y, z, yaw, GatherRespawnSeconds, "zone"));
            }
        }
    }

    /// <summary>The wanted grade, else the closest existing one of the family (0 = none).</summary>
    private static int ExistingGrade(int family, int grade, Func<int, WorldObjectDef?> findDef)
    {
        return Enumerable.Range(0, GradeFallbacks)
            .Select(step => family * 100 + grade + step)
            .FirstOrDefault(objectId => findDef(objectId) is not null);
    }

    private float Ground(int stageId, float x, float y, float z)
    {
        return navigation.HasTerrain(stageId) && navigation.GroundZ(stageId, x, y, z) is { } ground ? ground : z;
    }
}
