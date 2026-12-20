using Mistgate.GameData;
using Mistgate.GameData.Quests;

namespace Mistgate.Game.Guilds.Coop;

/// <summary>
/// Static guild cooperative mission data: the missions (GUILD_COOP_MISSION, disabled rows left out), the mission groups
/// (GUILD_COOP_MISSION_GROUP), which groups a coop development level draws from and how likely each is
/// (GUILD_COOP_MISSION_GROUP_LIST.GroupRate), and the GUILD_INFO rules: the development node and level that open the
/// content, the hours a new member waits before taking missions, how many missions a member holds at once and how many
/// clears a member gets per day. Each group's coop boss comes from <see cref="CoopBossDefs"/>.
/// </summary>
public sealed class GuildCoopMissionRegistry
{
    private const int RewardSlots = 3;
    private const int DefaultDevelopId = 101015;
    private const int DefaultDevelopLevel = 1;
    private const int DefaultJoinWaitHours = 24;
    private const int DefaultAcceptLimit = 1;
    private const int DefaultDailyClearLimit = 5;

    private static readonly string[] BoardColumns =
        ["Mission_Difficulty_Easy", "Mission_Difficulty_Normal", "Mission_Difficulty_Hard"];

    private readonly IReadOnlyDictionary<int, CoopMissionDef> _missions;
    private readonly IReadOnlyDictionary<int, CoopMissionGroupDef> _groups;
    private readonly IReadOnlyList<(int DevLevel, int GroupId, int Rate)> _groupList;
    private readonly IReadOnlyDictionary<int, CoopBossDef> _bosses;

    public GuildCoopMissionRegistry(GameTables data)
    {
        _missions = data.Table("GUILD_COOP_MISSION").Rows
            .Where(row => row.Int("GuildCoopMissionId") > 0 && row.Int("MissionDisable") == 0)
            .Select(ReadMission)
            .ToDictionary(mission => mission.MissionId);

        _groups = data.Table("GUILD_COOP_MISSION_GROUP").Rows
            .Where(row => row.Int("GuildCoopMissionGroupId") > 0)
            .Select(ReadGroup)
            .ToDictionary(group => group.GroupId);

        _groupList = data.Table("GUILD_COOP_MISSION_GROUP_LIST").Rows
            .Select(row => (row.Int("DevLevel"), row.Int("GuildCoopMissionGroupId"), row.Int("GroupRate")))
            .Where(entry => _groups.ContainsKey(entry.Item2))
            .ToList();

        _bosses = CoopBossDefs.Load(data);

        var info = data.Table("GUILD_INFO").Rows.FirstOrDefault();
        DevelopId = Positive(info?.Int("GuildCoopMission_DevId"), DefaultDevelopId);
        DevelopLevel = Positive(info?.Int("GuildCoopMission_DevLevel"), DefaultDevelopLevel);
        JoinWaitHours = Positive(info?.Int("GuildCoopMission_DefaultTimeLimit"), DefaultJoinWaitHours);
        AcceptLimit = Positive(info?.Int("GuildCoopMission_MissionAcceptLimitCount"), DefaultAcceptLimit);
        DailyClearLimit = Positive(info?.Int("GuildCoopMission_DailyMissionCompleteLimitCount"), DefaultDailyClearLimit);
    }

    /// <summary>GUILD_DEV_LEVEL node whose level opens the content and picks the mission groups.</summary>
    public int DevelopId { get; }

    /// <summary>Level of <see cref="DevelopId"/> the guild needs before it gets missions.</summary>
    public int DevelopLevel { get; }

    /// <summary>Hours a member must have been in the guild before taking or clearing missions.</summary>
    public int JoinWaitHours { get; }

    /// <summary>Missions a member may hold at the same time.</summary>
    public int AcceptLimit { get; }

    /// <summary>Mission clears a member gets per day.</summary>
    public int DailyClearLimit { get; }

    public IEnumerable<CoopMissionDef> Missions => _missions.Values;

    public CoopMissionDef? Mission(int missionId) => _missions.GetValueOrDefault(missionId);

    public CoopMissionGroupDef? Group(int groupId) => _groups.GetValueOrDefault(groupId);

    public bool IsMission(int missionId) => _missions.ContainsKey(missionId);

    /// <summary>The coop boss a completed group can summon.</summary>
    public CoopBossDef? Boss(int groupId) => _bosses.GetValueOrDefault(groupId);

    public IEnumerable<CoopBossDef> Bosses => _bosses.Values;

    /// <summary>The object is a coop boss summon object.</summary>
    public bool IsSummonObject(int objectId) => _bosses.Values.Any(boss => boss.ObjectId == objectId);

    /// <summary>
    /// A mission group for a guild whose coop development node is at <paramref name="developLevel"/>: drawn by GroupRate
    /// among the groups listed for that level (the highest listed level at or below it); 0 when none.
    /// </summary>
    public int PickGroup(int developLevel, Random random)
    {
        var listedLevel = _groupList
            .Where(entry => entry.DevLevel <= developLevel)
            .Select(entry => entry.DevLevel)
            .DefaultIfEmpty(0)
            .Max();

        var candidates = _groupList.Where(entry => entry.DevLevel == listedLevel && entry.Rate > 0).ToList();
        var roll = random.NextInt64(Math.Max(1, candidates.Sum(entry => (long)entry.Rate)));

        foreach (var candidate in candidates)
        {
            roll -= candidate.Rate;
            if (roll < 0)
            {
                return candidate.GroupId;
            }
        }

        return candidates.FirstOrDefault().GroupId;
    }

    /// <summary>A fresh board for a group: for each difficulty, as many distinct random missions as the group offers.</summary>
    public List<int> RollBoard(int groupId, Random random)
    {
        if (Group(groupId) is not { } group)
        {
            return [];
        }

        var board = new List<int>();
        for (var i = 0; i < group.BoardSizes.Count; i++)
        {
            var pool = Pool(groupId, CoopMissionGroupDef.DifficultyAt(i)).ToArray();
            random.Shuffle(pool);
            board.AddRange(pool.Take(group.BoardSizes[i]));
        }

        return board;
    }

    /// <summary>
    /// A mission of the same group and difficulty to take the place of a cleared one, not already on the board; null
    /// when the group has no other mission of that difficulty.
    /// </summary>
    public int? Replacement(int missionId, IReadOnlyCollection<int> board, Random random)
    {
        if (Mission(missionId) is not { } cleared)
        {
            return null;
        }

        var pool = Pool(cleared.GroupId, cleared.Difficulty)
            .Where(candidate => candidate != missionId && !board.Contains(candidate))
            .ToList();

        return pool.Count == 0 ? null : pool[random.Next(pool.Count)];
    }

    private IEnumerable<int> Pool(int groupId, int difficulty)
    {
        return _missions.Values
            .Where(mission => mission.GroupId == groupId && mission.Difficulty == difficulty)
            .Select(mission => mission.MissionId)
            .Order();
    }

    private static CoopMissionDef ReadMission(CsvRow row)
    {
        var rewards = Enumerable.Range(1, RewardSlots)
            .Select(slot => new CoopMissionReward(
                row.Int($"MissionRewardType{slot}"),
                row.Int($"MissionRewardId{slot}"),
                row.Long($"MissionRewardCount{slot}")))
            .Where(reward => reward.Type > 0 && reward.Count > 0)
            .ToList();

        return new CoopMissionDef(
            row.Int("GuildCoopMissionId"),
            row.Int("GuildCoopMissionGroupId"),
            row.Int("Mission_Difficulty"),
            (QuestMissionType)row.Int("MissionType"),
            row.Int("MissionTarget"),
            Math.Max(1, row.Int("Parameter1")),
            row.Int("Parameter2"),
            rewards);
    }

    private static CoopMissionGroupDef ReadGroup(CsvRow row)
    {
        var boardSizes = BoardColumns.Select(column => Math.Max(0, row.Int(column))).ToList();

        return new CoopMissionGroupDef(
            row.Int("GuildCoopMissionGroupId"),
            boardSizes,
            row.Long("NeedCoopPoint"),
            row.Int("CoopBossId"));
    }

    private static int Positive(int? value, int fallback) => value is > 0 ? value.Value : fallback;
}
