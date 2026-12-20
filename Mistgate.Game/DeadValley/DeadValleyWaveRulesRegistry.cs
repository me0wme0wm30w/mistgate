using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.Warp;
using Mistgate.GameData;

namespace Mistgate.Game.DeadValley;

/// <summary>
/// What appears in a Dead Valley battle and when, from the tables:
///  - the moments are the DEAD_VALLEY_PROGRESS rows of the battle's info, at IconPlaceTime seconds of battle time left;
///    each shows its minimap icon and its GenMessageString notice;
///  - the boss markers of the valley map (WAYPOINT_&lt;stage&gt; type 2, WayPointName = the boss's NameSid) place the
///    bosses; a NameSid shared by a look-alike monster names the one with a valley kill rule;
///  - the monster moments (IconPosType 1, by IconID) bring the bosses by size, smallest first (MonGrade), each with the
///    valley's appear notice of that size ("Multiple Yaksha Ghastly Souls...", "Relentless Sura Ghastly Soul...",
///    "The giant demon Agonizing Devilish Soul...");
///  - the type 14 markers of the map are the spots Cintamani Stones stand on. The map names them "Lucky Box" (five groups
///    of fifteen around the centre); the tables define no Lucky Box of their own (no object, monster, reward group or
///    moment), and the stones are the valley's box-shaped rewards (ObjMon_Bless_Box meshes), so they stand there (see
///    docs/inferred-data.md).
/// </summary>
public sealed class DeadValleyWaveRulesRegistry(GameTables data, DeadValleyRulesRegistry rules)
{
    private const int MonsterMarker = 2, StoneMarker = 14, MonsterMoment = 1;
    private const string Source = "dead valley";

    private static readonly int[] BossNotices = [1290146, 1290147, 1290148];

    private IReadOnlyList<MonsterSpawnPoint>? _bosses;
    private IReadOnlyList<float[]>? _stoneSpots;

    /// <summary>Every boss of the valley at its marker.</summary>
    public IReadOnlyList<MonsterSpawnPoint> Bosses => _bosses ??= LoadBosses();

    /// <summary>The Cintamani Stone spots.</summary>
    public IReadOnlyList<float[]> StoneSpots => _stoneSpots ??= Markers()
        .Where(row => row.Int("WayPointType") == StoneMarker)
        .Select(row => WaypointFinder.ParseXyz(row["Location"]))
        .ToList();

    /// <summary>The timed moments of a battle of info <paramref name="infoId"/>, earliest first.</summary>
    public IReadOnlyList<DeadValleyWave> Waves(int infoId)
    {
        var rows = data.Table("DEAD_VALLEY_PROGRESS").Rows.Where(row => row.Int("InfoID") == infoId).ToList();

        var monsterMoments = rows
            .Where(row => row.Int("IconPosType") == MonsterMoment)
            .OrderBy(row => row.Int("IconID"))
            .ToList();
        var grades = Bosses.Select(GradeOf).Distinct().Order().ToList();

        return rows
            .Select(row =>
            {
                var size = monsterMoments.IndexOf(row);
                var bosses = size >= 0 && size < grades.Count
                    ? Bosses.Where(boss => GradeOf(boss) == grades[size]).ToList()
                    : [];
                var notice = row.Int("GenMessageString") is > 0 and var message
                    ? message
                    : size >= 0 && size < BossNotices.Length ? BossNotices[size] : 0;

                return new DeadValleyWave(row.Int("Name"), row.Int("IconID"), row.Int("IconPlaceTime"), notice, bosses);
            })
            .OrderByDescending(wave => wave.RemainingSeconds)
            .ToList();
    }

    /// <summary>A Cintamani Stone of <paramref name="monsterId"/> on a stone spot.</summary>
    public MonsterSpawnPoint StoneAt(float[] spot, int monsterId) =>
        new(rules.StageId, monsterId, spot[0], spot[1], spot[2], 0, 1, MonsterSpawnPoint.NoRespawn, Source);

    private int GradeOf(MonsterSpawnPoint boss) => data.Table("MONSTER").Find("MonsterId", boss.MonsterId)?.Int("MonGrade") ?? 0;

    private List<MonsterSpawnPoint> LoadBosses()
    {
        var monsters = data.Table("MONSTER").Rows;

        return Markers()
            .Where(row => row.Int("WayPointType") == MonsterMarker)
            .Select(row => (
                Spot: WaypointFinder.ParseXyz(row["Location"]),
                Monster: monsters.FirstOrDefault(monster => monster.Int("NameSid") == row.Int("WayPointName")
                    && rules.ScoresMonster(monster.Int("MonsterId")))))
            .Where(marker => marker.Monster is not null)
            .Select(marker => new MonsterSpawnPoint(
                rules.StageId,
                marker.Monster!.Int("MonsterId"),
                marker.Spot[0],
                marker.Spot[1],
                marker.Spot[2],
                0,
                1,
                MonsterSpawnPoint.NoRespawn,
                Source))
            .ToList();
    }

    private IEnumerable<CsvRow> Markers() => data.Table($"WAYPOINT_{rules.StageId}").Rows;
}
