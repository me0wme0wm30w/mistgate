using Mistgate.Game.Guilds.Coop;
using Mistgate.GameData.Quests;

namespace Mistgate.Game.Guilds.DailyMissions;

/// <summary>
/// One GUILD_DAILY_MISSION row: what it counts (MissionType / MissionTarget / Parameter2, as cooperative missions do),
/// the count it needs (Parameter1), how often a member may clear it per day (Guild_Daily_Mission_MaxCnt) and the
/// rewards a clear brings to the guild (type 1 guild money, 5 guild exp) and to the member (1 money, 2 item).
/// </summary>
public sealed record GuildDailyMissionDef(
    int MissionId,
    QuestMissionType Type,
    int Target,
    int Count,
    int Detail,
    int MaxClears,
    IReadOnlyList<CoopMissionReward> GuildRewards,
    IReadOnlyList<CoopMissionReward> PersonalRewards)
{
    public const int GuildRewardMoney = 1;

    public const int GuildRewardExp = 5;

    public bool Matches(CoopMissionEvent gameEvent) => gameEvent.CountsFor(Type, Target, Detail);
}
