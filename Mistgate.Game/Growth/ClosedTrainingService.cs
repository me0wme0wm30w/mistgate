using Mistgate.Domain.Content;
using Mistgate.Game.Achievements;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Growth;

/// <summary>
/// Closed (seclusion) training: CLOSED_TRAINING_STATUS slots per class (TrainingStatusID, OpenConditionLevel,
/// TrainingMaxLevel), CLOSED_TRAINING_LEVEL costs and Success/Fail/CriticalFail rates (per 10000; a critical fail drops
/// 1-5 levels by CriticalFail_DownNLevel), CLOSED_TRAINING_COLLECT steps by total level. Levels persist (kind closed).
/// Each attempt (a success when the level rose) and the total level reached count on the play-data counters.
/// </summary>
public sealed class ClosedTrainingService(
    GameTables data,
    RewardService rewards,
    ContentProgressService progress,
    PlayDataService playData)
{
    private const int RateScale = 10000;
    private const int MaterialSlots = 2;
    private const int MaxCriticalDrop = 5;

    public IEnumerable<CsvRow> Statuses(int classId)
    {
        return data.Table("CLOSED_TRAINING_STATUS").Rows.Where(row => row.Int("ClassId") == classId);
    }

    public async Task<Dictionary<long, int>> LevelsAsync(long characterId)
    {
        var levels = await progress.ListAsync(characterId, ContentKinds.ClosedTraining);

        return levels.ToDictionary(entry => entry.Key, entry => (int)entry.Value);
    }

    public int CollectStep(int totalLevel)
    {
        return data.Table("CLOSED_TRAINING_COLLECT").Rows
            .Where(row => row.Int("TrainingTotalLevel") <= totalLevel)
            .Select(row => row.Int("CollectStep"))
            .DefaultIfEmpty(0)
            .Max();
    }

    /// <summary>Internal injury resistance: one point per collect step reached.</summary>
    public static int Resistance(int collectStep) => collectStep;

    public async Task<GAME_CLIENT_CLOSED_TRAINING_INFO> InfoAsync(long characterId)
    {
        var classId = await rewards.ClassIdAsync(characterId);
        var levels = await LevelsAsync(characterId);
        var info = new GAME_CLIENT_CLOSED_TRAINING_INFO();

        foreach (var group in Statuses(classId).GroupBy(status => status.Int("TrainingGroupID")))
        {
            var groupData = new _closed_training_data { TrainingGroupId = group.Key };
            groupData.StatusDataList.AddRange(group
                .OrderBy(status => status.Int("OrderNum"))
                .Select(status => new _closed_training_satus_data
                {
                    StatusId = status.Int("TrainingStatusID"),
                    StatusLevel = levels.GetValueOrDefault(status.Int("TrainingStatusID")),
                }));
            info.TrainingDataList.Add(groupData);
        }

        info.TotalLevel = levels.Values.Sum();
        info.CollectStep = CollectStep(info.TotalLevel);
        info.InternalInjuryResistance = Resistance(info.CollectStep);

        return info;
    }

    public async Task<(int Result, int Level, int CollectStep, RewardBag Bag)> UpgradeAsync(long characterId, int statusId)
    {
        var bag = new RewardBag();
        var status = data.Table("CLOSED_TRAINING_STATUS").Find("TrainingStatusID", statusId);
        if (status is null)
        {
            return ((int)PacketError.ClosedTrainingNotMeetingOpenConditions, 0, 0, bag);
        }

        var statusProgress = await progress.GetAsync(characterId, ContentKinds.ClosedTraining, statusId);
        var level = (int)statusProgress.Value;

        if (await rewards.LevelAsync(characterId) < status.Int("OpenConditionLevel"))
        {
            return ((int)PacketError.ClosedTrainingNotMeetingOpenConditions, level, 0, bag);
        }

        if (level >= status.Int("TrainingMaxLevel"))
        {
            return ((int)PacketError.ClosedTrainingMaxLevelReachead, level, 0, bag);
        }

        var levelRow = data.Table("CLOSED_TRAINING_LEVEL")
            .Where("TrainingStatusId", statusId)
            .FirstOrDefault(row => row.Int("TrainingLevel") == level + 1);
        if (levelRow is null)
        {
            return ((int)PacketError.ClosedTrainingMaxLevelReachead, level, 0, bag);
        }

        var payError = await PayAsync(characterId, levelRow, bag);
        if (payError != 0)
        {
            return (payError, level, 0, bag);
        }

        var levelBefore = level;
        level = RollLevel(levelRow, level);

        statusProgress.Value = level;
        statusProgress.Time = UnixTime.Now;
        ContentProgressService.Touch(statusProgress);
        await rewards.SaveAsync();

        var totalLevel = (await LevelsAsync(characterId)).Values.Sum();
        await CountAsync(characterId, level > levelBefore, totalLevel);

        return (0, level, CollectStep(totalLevel), bag);
    }

    /// <summary>The attempt and the total level reached on the closed training play-data counters.</summary>
    private async Task CountAsync(long characterId, bool succeeded, int totalLevel)
    {
        await playData.RecordAsync(null, characterId, PlayDataEvents.ClosedTrainingAttempted(succeeded));
        await playData.RecordAsync(null, characterId, PlayDataEvents.ClosedTrainingTotalReached(), totalLevel);
    }

    /// <summary>Spends the money cost, then each material; returns the error of the first one that falls short.</summary>
    private async Task<int> PayAsync(long characterId, CsvRow levelRow, RewardBag bag)
    {
        if (!await rewards.SpendAsync(characterId, levelRow.Long("Training_NeedCostId"), levelRow.Long("Training_NeedCostCount"), bag))
        {
            return (int)PacketError.ClosedTrainingNotEnoughMoney;
        }

        for (var slot = 1; slot <= MaterialSlots; slot++)
        {
            var itemId = levelRow.Long($"Training_NeedUse0{slot}Id");
            var count = levelRow.Long($"Training_NeedItem0{slot}Count");
            if (!await rewards.SpendAsync(characterId, itemId, count, bag))
            {
                return (int)PacketError.ClosedTrainingNotEnoughMeterial;
            }
        }

        return 0;
    }

    /// <summary>Success raises the level; a critical fail drops it by a rolled 1-5 levels; a plain fail keeps it.</summary>
    private static int RollLevel(CsvRow levelRow, int level)
    {
        var roll = Random.Shared.Next(RateScale);
        var successRate = levelRow.Int("Training_Success");
        var failRate = levelRow.Int("Training_Fail");

        if (roll < successRate)
        {
            return level + 1;
        }

        if (roll < successRate + failRate || levelRow.Int("Training_CriticalFail") <= 0)
        {
            return level;
        }

        var dropRoll = Random.Shared.Next(RateScale);
        for (var drop = 1; drop <= MaxCriticalDrop; drop++)
        {
            var dropRate = levelRow.Int($"CriticalFail_Down{drop}Level");
            if (dropRoll < dropRate)
            {
                return Math.Max(0, level - drop);
            }

            dropRoll -= dropRate;
        }

        return level;
    }
}
