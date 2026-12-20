using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Passes;

/// <summary>Event mission passes (EVENT_MISSION_PASS_REWARD): pass steps per group and their rewards.</summary>
public sealed class MissionPassService(GameTables data, RewardService rewards, ContentProgressService progress)
{
    /// <summary>Progress rows are keyed by event and group together: eventId * GroupKeyFactor + groupId.</summary>
    private const long GroupKeyFactor = 1000;

    private const int RewardSlots = 2;

    public List<CsvRow> MissionPassRows(long eventId) => data.Table("EVENT_MISSION_PASS_REWARD").Where("EventId", eventId).ToList();

    /// <summary>Condition progress: the server does not track mission conditions, so every condition reports its highest requirement.</summary>
    public List<_mission_data_info> MissionData(long eventId)
    {
        return MissionPassRows(eventId)
            .GroupBy(row => row.Int("ConditionGroupId"))
            .Select(condition => new _mission_data_info
            {
                ConditionId = condition.Key,
                ConditionCount = condition.Max(row => row.Int("EventStepCompleteCount")),
            })
            .ToList();
    }

    public async Task<List<_mission_pass_info>> MissionPassAsync(long characterId, long eventId)
    {
        var passes = new List<_mission_pass_info>();
        var groupIds = MissionPassRows(eventId).Select(row => row.Int("GroupId")).Distinct();

        foreach (var groupId in groupIds)
        {
            var groupProgress = await progress.FindAsync(characterId, ContentKinds.MissionPass, ProgressKey(eventId, groupId));
            passes.Add(new _mission_pass_info { PassGroupId = groupId, PassStep = (int)(groupProgress?.Value ?? 0) });
        }

        return passes;
    }

    public async Task<(int Result, RewardBag Bag, int Step, bool More)> MissionPassRewardAsync(
        long characterId, long eventId, int groupId, int step)
    {
        var bag = new RewardBag();
        var steps = MissionPassRows(eventId)
            .Where(row => row.Int("GroupId") == groupId)
            .OrderBy(row => row.Int("EventStep"))
            .ToList();

        var groupProgress = await progress.GetAsync(characterId, ContentKinds.MissionPass, ProgressKey(eventId, groupId));
        var currentStep = (int)groupProgress.Value;
        var nextStep = currentStep + 1;

        if (step != 0 && step != nextStep)
        {
            var hasMore = steps.Any(row => row.Int("EventStep") > groupProgress.Value);
            return ((int)PacketError.UserEventInvalidEventStep, bag, currentStep, hasMore);
        }

        var stepRow = steps.FirstOrDefault(row => row.Int("EventStep") == nextStep);
        if (stepRow is null)
        {
            return ((int)PacketError.UserEventAlreadyParticipate, bag, currentStep, false);
        }

        for (var slot = 1; slot <= RewardSlots; slot++)
        {
            await rewards.GrantAsync(
                characterId,
                stepRow.Long($"RewardId{slot}"),
                stepRow.Long($"RewardCount{slot}"),
                bag,
                stepRow.Int($"RewardType{slot}"));
        }

        groupProgress.Value = nextStep;
        groupProgress.Time = UnixTime.Now;
        ContentProgressService.Touch(groupProgress);
        await rewards.SaveAsync();

        return (0, bag, nextStep, steps.Any(row => row.Int("EventStep") > nextStep));
    }

    private static long ProgressKey(long eventId, int groupId) => eventId * GroupKeyFactor + groupId;
}
