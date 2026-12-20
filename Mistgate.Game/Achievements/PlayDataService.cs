using Mistgate.Game.Characters;
using Mistgate.Game.Costs;
using Mistgate.GameData;
using Mistgate.GameData.Quests;
using Mistgate.Net.Handling;
using Mistgate.Persistence;

namespace Mistgate.Game.Achievements;

/// <summary>
/// Counts what a player does on the play-data counters (PLAYDATA) that achievements, fame quests, titles and the
/// play-data quest objectives read: every counter an event matches changes, and the player (when online) gets the
/// changed counters in one play-data sync. Counting never joins the caller's unit of work: recorded events count at once
/// in their own scope (<see cref="PlayDataRecorderRegistry"/>), tracked events count only after the caller's next
/// successful save. Achievements, titles and fame quests read the counters when asked, so they see a change at once.
/// </summary>
public sealed class PlayDataService(
    PlayDataRegistry registry,
    PlayDataStageRegistry stages,
    PlayDataRecorderRegistry recorder,
    GameDbContext db,
    GameTables data)
{
    /// <summary>Quest type of the missions (QUEST_MISSION rows).</summary>
    private const int MissionQuestType = 2;

    private readonly Dictionary<long, List<PlayDataChange>> _pending = [];

    private PacketContext? _pendingContext;

    /// <summary>Count <paramref name="events"/> (by <paramref name="amount"/>) now.</summary>
    public Task RecordAsync(PacketContext? ctx, long characterId, IEnumerable<PlayDataEvent> events, long amount = 1)
    {
        var batch = new PlayDataBatch(characterId, registry.Changes(events, amount));

        return recorder.RecordManyAsync(ctx, [batch]);
    }

    /// <summary>One character's counts, for <see cref="RecordManyAsync"/>.</summary>
    public PlayDataBatch Batch(long characterId, IEnumerable<PlayDataEvent> events, long amount = 1)
    {
        return new PlayDataBatch(characterId, registry.Changes(events, amount));
    }

    /// <summary>Count several characters' events now, together.</summary>
    public Task RecordManyAsync(IReadOnlyCollection<PlayDataBatch> batches) => recorder.RecordManyAsync(null, batches);

    /// <summary>Count <paramref name="events"/> once the caller's unit of work is saved (nothing if it never is).</summary>
    public Task TrackAsync(PacketContext? ctx, long characterId, IEnumerable<PlayDataEvent> events, long amount = 1)
    {
        return TrackChangesAsync(ctx, characterId, registry.Changes(events, amount));
    }

    /// <summary>
    /// A quest finished: its rewards count as money gained and items obtained, and the quest counts by quest type, the
    /// stage it was done in, the stage's group, (missions) the mission group and (requests) the stage it was accepted in.
    /// </summary>
    public Task QuestCompletedAsync(PacketContext? ctx, long characterId, int classId, int questType, QuestDef quest)
    {
        var changes = MoneyChanges(MoneyId.Copper, quest.RewardGold)
            .Concat(MoneyChanges(quest.RewardCostId, quest.RewardCostId > 0 ? quest.RewardCostCount : 0))
            .Concat(quest.RewardItems.SelectMany(reward => ItemChanges(reward.ItemFor(classId), Math.Max(1, reward.Count))))
            .ToList();

        var mission = questType == MissionQuestType ? data.Table("QUEST_MISSION").Find("MissionId", quest.QuestId) : null;
        var stageGroup = data.Table("STAGE").Find("StageID", quest.MissionStageId)?.Int("StageGroup") ?? 0;
        var missionGroup = mission?.Int("StageGroup") ?? 0;
        var repeatable = (mission?.Int("MissionRepeat") ?? 0) > 0;

        var events = PlayDataEvents.QuestCompleted(
            quest.QuestId,
            questType,
            quest.MissionStageId,
            stageGroup,
            missionGroup,
            repeatable);
        changes.AddRange(registry.Changes(events, 1));
        changes.AddRange(registry.Changes(RequestEvents(questType, quest.QuestId), 1));

        return recorder.RecordManyAsync(ctx, [new PlayDataBatch(characterId, changes)]);
    }

    /// <summary>An item came into the bag (counted once the caller saves).</summary>
    public Task ItemObtainedAsync(PacketContext? ctx, long characterId, int itemId, long count)
    {
        return TrackChangesAsync(ctx, characterId, ItemChanges(itemId, count));
    }

    /// <summary>A currency changed by <paramref name="delta"/>: gained or spent (counted once the caller saves).</summary>
    public Task MoneyChangedAsync(PacketContext? ctx, long characterId, int moneyId, long delta)
    {
        return TrackChangesAsync(ctx, characterId, MoneyChanges(moneyId, delta));
    }

    /// <summary>The player loaded a stage: a stage other than the one it was last in counts as entered, by stage type.</summary>
    public Task StageEnteredAsync(PacketContext? ctx, long characterId, int stageId)
    {
        if (!stages.Enter(characterId, stageId))
        {
            return Task.CompletedTask;
        }

        return RecordAsync(ctx, characterId, PlayDataEvents.StageEntered(StageType(stageId)));
    }

    /// <summary>The player cleared a stage: by stage type and by the stage itself.</summary>
    public Task StageClearedAsync(PacketContext? ctx, long characterId, int stageId)
    {
        return RecordAsync(ctx, characterId, PlayDataEvents.StageCleared(stageId, StageType(stageId)));
    }

    /// <summary>An object gathered: by its gather type, the money it yielded (0 if none) and the stage type it stands in.</summary>
    public Task GatheredAsync(PacketContext? ctx, long characterId, int gatherType, int moneyId, int stageId)
    {
        return RecordAsync(ctx, characterId, PlayDataEvents.Gathered(gatherType, moneyId, StageType(stageId)));
    }

    /// <summary>The stage type of a stage (STAGE.StageType), 0 when unknown.</summary>
    public int StageType(int stageId)
    {
        return data.Stages.TryGetValue(stageId, out var stage) && int.TryParse(stage.StageType, out var type) ? type : 0;
    }

    /// <summary>A finished request quest also counts by the stage it was accepted in (QUEST_REQUEST.RequestGetStageId).</summary>
    private PlayDataEvent[] RequestEvents(int questType, int questId)
    {
        if (questType != QuestTable.RequestQuestType)
        {
            return [];
        }

        var acceptStage = data.Table("QUEST_REQUEST").Find("RequestId", questId)?.Int("RequestGetStageId") ?? 0;

        return PlayDataEvents.RequestCompleted(acceptStage);
    }

    /// <summary>The tracked counts of a saved unit of work.</summary>
    private Task FlushAsync()
    {
        var batches = _pending.Select(entry => new PlayDataBatch(entry.Key, entry.Value)).ToList();
        var ctx = _pendingContext;
        _pending.Clear();
        _pendingContext = null;

        return recorder.RecordManyAsync(ctx, batches);
    }

    private Task TrackChangesAsync(PacketContext? ctx, long characterId, List<PlayDataChange> changes)
    {
        if (characterId <= 0 || changes.Count == 0)
        {
            return Task.CompletedTask;
        }

        if (_pending.Count == 0)
        {
            db.AfterNextSave(FlushAsync);
        }

        if (!_pending.TryGetValue(characterId, out var pending))
        {
            _pending[characterId] = pending = [];
        }

        pending.AddRange(changes);
        _pendingContext ??= ctx;

        return Task.CompletedTask;
    }

    private List<PlayDataChange> ItemChanges(int itemId, long count)
    {
        var item = data.Table("ITEM").Find("ItemId", itemId);
        if (item is null || count <= 0)
        {
            return [];
        }

        var events = PlayDataEvents.ItemObtained(itemId, item.Int("MainType"), item.Int("SubType"), item.Int("Grade"));

        return registry.Changes(events, count);
    }

    private List<PlayDataChange> MoneyChanges(int moneyId, long delta)
    {
        if (delta == 0)
        {
            return [];
        }

        var events = delta > 0 ? PlayDataEvents.MoneyGained(moneyId) : PlayDataEvents.MoneySpent(moneyId);

        return registry.Changes(events, Math.Abs(delta));
    }
}
