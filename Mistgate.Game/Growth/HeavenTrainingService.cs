using Mistgate.Domain.Content;
using Mistgate.Game.Achievements;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.Game.Rolls;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Growth;

/// <summary>
/// Heaven training (HEAVEN_TRAINING / _LEVEL / _GRADE). Per group: node levels (heaven.node, key group*1000+node,
/// Value2 = level) and the grade ("turn circle", heaven.grade: Value = grade, Time = upgrade end, Value2 = slump end,
/// Data = random options). A level-up attempt rolls success / fail / critical fail: success climbs 1-3 levels,
/// a critical fail drops 0-3 levels and starts a slump that blocks training. Each attempt and each grade reached count
/// on the Constitution play-data counters.
/// </summary>
public sealed class HeavenTrainingService(
    GameTables data,
    RewardService rewards,
    ContentProgressService progress,
    RandomOptionService options,
    PlayDataService playData)
{
    private const long NodeKeyFactor = 1000L;
    private const long MinSlumpHelpSeconds = 60;

    private HeavenTrainingCosts Costs => new(rewards);

    public IEnumerable<CsvRow> Groups(int classId)
    {
        return data.Table("HEAVEN_TRAINING").Rows.Where(row => row.Int("ClassId") == classId);
    }

    public CsvRow? GradeRow(int group, long grade)
    {
        return data.Table("HEAVEN_TRAINING_GRADE")
            .Where("HeavenTrainingGroupId", group)
            .FirstOrDefault(row => row.Int("HeavenTraining_Grade") == grade);
    }

    public Task<ContentProgress> GradeAsync(long characterId, int group)
    {
        return progress.GetAsync(characterId, ContentKinds.HeavenGrade, group);
    }

    public static long NodeKey(int group, int node) => group * NodeKeyFactor + node;

    public async Task<(List<_node_info> Nodes, List<_grade_info> Grades)> InfoAsync(long characterId)
    {
        var classId = await rewards.ClassIdAsync(characterId);

        var nodeRows = await progress.ListAsync(characterId, ContentKinds.HeavenNode);
        var nodes = nodeRows
            .Select(node => new _node_info
            {
                GroupId = (int)(node.Key / NodeKeyFactor),
                Node = (int)node.Value,
                Level = (int)node.Value2,
            })
            .ToList();

        var grades = new List<_grade_info>();
        var groupIds = Groups(classId).Select(row => row.Int("HeavenTrainingGroupId")).Distinct();

        foreach (var groupId in groupIds)
        {
            var grade = await progress.FindAsync(characterId, ContentKinds.HeavenGrade, groupId);
            grades.Add(GradeView(groupId, grade));
        }

        return (nodes, grades);
    }

    public static _grade_info GradeView(int group, ContentProgress? grade)
    {
        var view = new _grade_info
        {
            GroupId = group,
            Grade = (int)(grade?.Value ?? 0),
            UpgradeRemainTime = (int)Math.Max(0, (grade?.Time ?? 0) - UnixTime.Now),
            SlumpExpireTime = (int)Math.Max(0, grade?.Value2 ?? 0),
        };

        if (grade is not null)
        {
            view.RandomOptionList.AddRange(RandomOptionService.Decode(grade.Data));
        }

        return view;
    }

    /// <summary>Level-up attempt on the node of HEAVEN_TRAINING_LEVEL row <paramref name="tableId"/>.</summary>
    public async Task<(int Result, int Fluctuation, int Node, int Level, RewardBag Bag)> LevelUpAsync(
        long characterId,
        long tableId)
    {
        var bag = new RewardBag();

        var tableRow = data.Table("HEAVEN_TRAINING_LEVEL").Find("UniqueId", tableId);
        if (tableRow is null)
        {
            return ((int)PacketError.HeavenTrainingTableError, 0, 0, 0, bag);
        }

        var classId = await rewards.ClassIdAsync(characterId);
        if (tableRow.Int("ClassId") != classId)
        {
            return ((int)PacketError.HeavenTrainingNotMatchClassId, 0, 0, 0, bag);
        }

        var group = tableRow.Int("HeavenTrainingGroupId");
        var node = tableRow.Int("HeavenTraining_NodeGroup");
        var grade = await GradeAsync(characterId, group);

        if (grade.Value2 > UnixTime.Now)
        {
            return ((int)PacketError.HeavenTrainingSlumpNotExpired, 0, node, 0, bag);
        }

        if (grade.Time > UnixTime.Now)
        {
            return ((int)PacketError.HeavenTrainingAlreadyLevelupProcessing, 0, node, 0, bag);
        }

        var nodeState = await progress.GetAsync(characterId, ContentKinds.HeavenNode, NodeKey(group, node));
        nodeState.Value = node;

        var level = (int)nodeState.Value2;
        var nodeLevels = Levels(group, classId, node);
        var currentRow = nodeLevels.FirstOrDefault(row => row.Int("HeavenTraining_Level") == level);
        var levelCap = LevelCap(nodeLevels, grade.Value);

        if (currentRow is null || level >= levelCap)
        {
            return ((int)PacketError.HeavenTrainingNoMoreLevelup, 0, node, level, bag);
        }

        if (!await Costs.PayAsync(characterId, currentRow, bag))
        {
            return ((int)PacketError.HeavenTrainingNotEnoughMeterial, 0, node, level, bag);
        }

        var levelChange = HeavenTrainingRoll.LevelChange(currentRow, level, levelCap, out var criticalFail);
        if (criticalFail)
        {
            grade.Value2 = UnixTime.Now + currentRow.Long("HeavenTraining_CriticalFailTimeSec");
            ContentProgressService.Touch(grade);
        }

        nodeState.Value2 = level + levelChange;
        ContentProgressService.Touch(nodeState);
        await playData.TrackAsync(null, characterId, PlayDataEvents.ConstitutionImproved());

        await rewards.SaveAsync();

        return (0, levelChange, node, (int)nodeState.Value2, bag);
    }

    /// <summary>Start the grade upgrade timer (pays the HEAVEN_TRAINING_GRADE row of the current grade).</summary>
    public async Task<(int Result, long Expire, RewardBag Bag)> TurnCircleUpAsync(long characterId, int group)
    {
        var bag = new RewardBag();

        var grade = await GradeAsync(characterId, group);
        if (grade.Time > 0)
        {
            return ((int)PacketError.HeavenTrainingAlreadyLevelupProcessing, grade.Time, bag);
        }

        var row = GradeRow(group, grade.Value);
        if (row is null || GradeRow(group, grade.Value + 1) is null)
        {
            return ((int)PacketError.HeavenTrainingAlreadyMaxLevel, 0, bag);
        }

        var requiredLevel = row.Int("HeavenTraining_NeedLevel");
        if (requiredLevel > 0 && await rewards.LevelAsync(characterId) < requiredLevel)
        {
            return ((int)PacketError.HeavenTrainingCanNotCircleUp, 0, bag);
        }

        if (!await Costs.PayAsync(characterId, row, bag))
        {
            return ((int)PacketError.HeavenTrainingNotEnoughMeterial, 0, bag);
        }

        grade.Time = UnixTime.Now + Math.Max(1, row.Long("HeavenTraining_UpgradeTimeSec"));
        ContentProgressService.Touch(grade);

        await rewards.SaveAsync();

        return (0, grade.Time, bag);
    }

    /// <summary>Shorten the running upgrade (or slump) timer; <paramref name="seconds"/> 0 = finish now.</summary>
    public async Task<(int Result, ContentProgress Grade)> AccelerateAsync(
        long characterId,
        int group,
        bool slump,
        long seconds)
    {
        var grade = await GradeAsync(characterId, group);
        var endsAt = slump ? grade.Value2 : grade.Time;

        if (endsAt <= UnixTime.Now)
        {
            return ((int)PacketError.HeavenTrainingInvalidTime, grade);
        }

        endsAt = seconds <= 0 ? UnixTime.Now : Math.Max(UnixTime.Now, endsAt - seconds);

        if (slump)
        {
            grade.Value2 = endsAt;
        }
        else
        {
            grade.Time = endsAt;
        }

        ContentProgressService.Touch(grade);
        await progress.SaveAsync();

        return (0, grade);
    }

    /// <summary>Guild-help registration: shortens the running timer by the grade row's guild help time.</summary>
    public async Task<ContentProgress> RegisterHelpAsync(long characterId, int group, bool slump)
    {
        var grade = await GradeAsync(characterId, group);
        var helpSeconds = GradeRow(group, grade.Value)?.Long("HeavenTraining_GuildHelpTimeSec") ?? 0;

        if (slump)
        {
            if (grade.Value2 > UnixTime.Now)
            {
                grade.Value2 = Math.Max(UnixTime.Now, grade.Value2 - Math.Max(MinSlumpHelpSeconds, helpSeconds));
            }
        }
        else if (grade.Time > UnixTime.Now)
        {
            grade.Time = Math.Max(UnixTime.Now, grade.Time - helpSeconds);
        }

        ContentProgressService.Touch(grade);
        await progress.SaveAsync();

        return grade;
    }

    public async Task<(int Result, List<ItemOptionInfo> Options)> CompleteCircleUpAsync(long characterId, int group)
    {
        var grade = await GradeAsync(characterId, group);
        if (grade.Time == 0 || grade.Time > UnixTime.Now)
        {
            return ((int)PacketError.HeavenTrainingInvalidTime, RandomOptionService.Decode(grade.Data));
        }

        grade.Value++;
        grade.Time = 0;

        var row = GradeRow(group, grade.Value);
        var gradeOptions = RandomOptionService.Decode(grade.Data);

        if (row is not null)
        {
            AddGradeOptions(row, gradeOptions);
        }

        grade.Data = RandomOptionService.Encode(gradeOptions);
        ContentProgressService.Touch(grade);
        await playData.TrackAsync(null, characterId, PlayDataEvents.ConstitutionPromoted());
        await progress.SaveAsync();

        return (0, gradeOptions);
    }

    public async Task<(int Result, RewardBag Bag, List<ItemOptionInfo> Undecided)> ChangeOptionAsync(
        long characterId,
        int group)
    {
        var bag = new RewardBag();
        var grade = await GradeAsync(characterId, group);
        var row = GradeRow(group, grade.Value);
        var current = RandomOptionService.Decode(grade.Data);

        if (row is null || current.Count == 0)
        {
            return ((int)PacketError.HeavenTrainingNotExistsHoldoption, bag, []);
        }

        var payError = await Costs.PayOptionChangeAsync(characterId, row, bag);
        if (payError != 0)
        {
            return (payError, bag, []);
        }

        var rolled = options.Roll(row.Long("HeavenTraining_RandomOptionGroupId"), current.Count);

        var undecided = await progress.GetAsync(characterId, ContentKinds.HeavenUndecided, group);
        undecided.Data = RandomOptionService.Encode(rolled);
        undecided.Time = UnixTime.Now;
        ContentProgressService.Touch(undecided);

        await rewards.SaveAsync();

        return (0, bag, rolled);
    }

    public async Task<(int Group, List<ItemOptionInfo> Options)> UndecidedAsync(long characterId, int group)
    {
        var rows = await progress.ListAsync(characterId, ContentKinds.HeavenUndecided);
        var undecided = rows.FirstOrDefault(row => (group == 0 || row.Key == group) && row.Data != "");

        if (undecided is null)
        {
            return (0, []);
        }

        return ((int)undecided.Key, RandomOptionService.Decode(undecided.Data));
    }

    public async Task<(int Result, List<ItemOptionInfo> Options)> DecideAsync(long characterId, int group, bool takeNew)
    {
        var grade = await GradeAsync(characterId, group);
        var undecided = await progress.FindAsync(characterId, ContentKinds.HeavenUndecided, group);

        if (undecided is null || undecided.Data == "")
        {
            return ((int)PacketError.HeavenTrainingNotExistsHoldoption, RandomOptionService.Decode(grade.Data));
        }

        if (takeNew)
        {
            grade.Data = undecided.Data;
        }

        undecided.Data = "";
        ContentProgressService.Touch(undecided);
        ContentProgressService.Touch(grade);
        await progress.SaveAsync();

        return (0, RandomOptionService.Decode(grade.Data));
    }

    /// <summary>Remove an expired slump.</summary>
    public async Task<(int Result, long Expire)> RemoveSlumpAsync(long characterId, int group)
    {
        var grade = await GradeAsync(characterId, group);
        if (grade.Value2 > UnixTime.Now)
        {
            return ((int)PacketError.HeavenTrainingSlumpNotExpired, grade.Value2);
        }

        grade.Value2 = 0;
        ContentProgressService.Touch(grade);
        await progress.SaveAsync();

        return (0, 0);
    }

    private List<CsvRow> Levels(int group, int classId, int node)
    {
        return data.Table("HEAVEN_TRAINING_LEVEL")
            .Where("HeavenTrainingGroupId", group)
            .Where(row => row.Int("ClassId") == classId && row.Int("HeavenTraining_NodeGroup") == node)
            .ToList();
    }

    /// <summary>Highest level reachable with the current grade (rows of grade up to one above it).</summary>
    private static int LevelCap(List<CsvRow> nodeLevels, long grade)
    {
        return nodeLevels
            .Where(row => row.Int("HeavenTraining_Grade") <= grade + 1)
            .Select(row => row.Int("HeavenTraining_Level"))
            .DefaultIfEmpty(0)
            .Max();
    }

    /// <summary>Adds the new grade's random options, up to the grade's option count limit.</summary>
    private void AddGradeOptions(CsvRow gradeRow, List<ItemOptionInfo> gradeOptions)
    {
        var maxOptions = gradeRow.Int("HeavenTraining_RandomOptionCountMax");
        var freeSlots = Math.Max(0, maxOptions - gradeOptions.Count);
        var addCount = Math.Min(gradeRow.Int("HeavenTraining_RandomOptionAdd"), freeSlots);
        var rolled = options.Roll(gradeRow.Long("HeavenTraining_RandomOptionGroupId"), addCount);

        foreach (var option in rolled)
        {
            option.Slot = (uint)(gradeOptions.Count + 1);
            gradeOptions.Add(option);
        }
    }
}
