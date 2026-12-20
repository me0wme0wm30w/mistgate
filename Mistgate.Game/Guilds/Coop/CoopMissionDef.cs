using Mistgate.GameData.Quests;

namespace Mistgate.Game.Guilds.Coop;

/// <summary>
/// One GUILD_COOP_MISSION row: the group and difficulty it is offered in, what it counts (MissionType, MissionTarget,
/// Parameter2), how many it needs (Parameter1) and its rewards.
/// </summary>
public sealed record CoopMissionDef(
    int MissionId,
    int GroupId,
    int Difficulty,
    QuestMissionType Type,
    int Target,
    int Count,
    int Detail,
    IReadOnlyList<CoopMissionReward> Rewards)
{
    /// <summary>Coop points a clear brings to the guild.</summary>
    public long CoopPoint => Rewards.Where(reward => reward.IsCoopPoint).Sum(reward => reward.Count);

    public bool Matches(CoopMissionEvent gameEvent) => gameEvent.CountsFor(Type, Target, Detail);
}
