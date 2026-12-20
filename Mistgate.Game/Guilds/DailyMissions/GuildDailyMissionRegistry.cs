using Mistgate.Game.Guilds.Coop;
using Mistgate.GameData;
using Mistgate.GameData.Quests;

namespace Mistgate.Game.Guilds.DailyMissions;

/// <summary>The enabled guild daily missions (GUILD_DAILY_MISSION with Guild_Daily_Mission_Enable = 1).</summary>
public sealed class GuildDailyMissionRegistry(GameTables data)
{
    private const int RewardSlots = 5;

    private readonly Lazy<IReadOnlyDictionary<int, GuildDailyMissionDef>> _missions = new(() => Load(data));

    public IEnumerable<GuildDailyMissionDef> Missions => _missions.Value.Values;

    public GuildDailyMissionDef? Mission(int missionId) => _missions.Value.GetValueOrDefault(missionId);

    private static IReadOnlyDictionary<int, GuildDailyMissionDef> Load(GameTables data)
    {
        return data.Table("GUILD_DAILY_MISSION").Rows
            .Where(row => row.Int("Guild_Daily_MissionId") > 0 && row.Int("Guild_Daily_Mission_Enable") == 1)
            .Select(Read)
            .ToDictionary(mission => mission.MissionId);
    }

    private static GuildDailyMissionDef Read(CsvRow row)
    {
        return new GuildDailyMissionDef(
            row.Int("Guild_Daily_MissionId"),
            (QuestMissionType)row.Int("MissionType"),
            row.Int("MissionTarget"),
            Math.Max(1, row.Int("Parameter1")),
            row.Int("Parameter2"),
            Math.Max(1, row.Int("Guild_Daily_Mission_MaxCnt")),
            Rewards(row, "Guild_Reward"),
            Rewards(row, "Personal_Reward"));
    }

    private static List<CoopMissionReward> Rewards(CsvRow row, string prefix)
    {
        return Enumerable.Range(1, RewardSlots)
            .Select(slot => new CoopMissionReward(
                row.Int($"{prefix}_Type{slot}"),
                row.Int($"{prefix}_Value{slot}_1"),
                row.Long($"{prefix}_Value{slot}_2")))
            .Where(reward => reward.Type > 0 && reward.Count > 0)
            .ToList();
    }
}
