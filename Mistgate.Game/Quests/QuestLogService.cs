using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Quests;
using Mistgate.GameData.Quests;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Quests;

/// <summary>
/// A character's quest log: lookup, the client view of a quest (main story quests carry State = row + 1), and the
/// simple log changes (accept / cancel a side quest, reset a failed row). Row progress, completion and rewards are
/// <see cref="QuestService"/>.
/// </summary>
public sealed class QuestLogService(GameDbContext db, QuestTable table)
{
    /// <summary>The character's log entry for a quest (tracked: changes are saved with the request).</summary>
    public Task<CharacterQuest?> FindAsync(long characterId, int questIndex)
    {
        return db.Quests.FirstOrDefaultAsync(quest => quest.CharacterId == characterId && quest.QuestIndex == questIndex);
    }

    /// <summary>The row the quest is on (for Completable: the row that was just finished).</summary>
    public static int CurrentRow(QuestDef questDef, CharacterQuest quest)
    {
        var justFinished = quest.State == QuestState.Completable && quest.CurrentCount > 0;

        return justFinished ? questDef.RowAt(quest.CurrentCount - 1) : questDef.RowAt(quest.CurrentCount);
    }

    /// <summary>
    /// Client view of a quest: open main story and Mystery (relation) quests carry State = row + 1 and the count inside
    /// that row.
    /// </summary>
    public _character_quest ToWire(CharacterQuest quest)
    {
        var wire = new _character_quest
        {
            QuestIndex = quest.QuestIndex,
            State = (int)quest.State,
            CurrentCount = quest.CurrentCount,
            QuestType = quest.QuestType,
        };

        var isRowQuest = quest.QuestType is QuestTable.MainQuestType or QuestTable.RelationQuestType;
        if (isRowQuest && quest.State != QuestState.Completed && table.Get(quest.QuestIndex) is { } definition)
        {
            var row = CurrentRow(definition, quest);
            wire.State = row + 1;
            wire.CurrentCount = Math.Max(0, quest.CurrentCount - definition.RowStart(row));
        }

        return wire;
    }

    /// <summary>Wire state (row + 1) of a character's quest; 1 when unknown.</summary>
    public async Task<int> WireStateAsync(long characterId, int questIndex)
    {
        var quest = await FindAsync(characterId, questIndex);

        return quest is null ? 1 : ToWire(quest).State;
    }

    /// <summary>Start a (side) quest step for the character. Returns false if unknown or already taken.</summary>
    public async Task<bool> AcceptAsync(long characterId, int questIndex, int questType)
    {
        var definition = table.Get(questIndex);
        if (definition is null || await FindAsync(characterId, questIndex) is not null)
        {
            return false;
        }

        db.Quests.Add(new CharacterQuest
        {
            CharacterId = characterId,
            QuestIndex = questIndex,
            State = QuestState.InProgress,
            QuestType = questType > 0 ? questType : definition.QuestType,
        });

        await db.SaveChangesAsync();

        return true;
    }

    /// <summary>Abandon an unfinished quest step.</summary>
    public async Task<bool> CancelAsync(long characterId, int questIndex)
    {
        var quest = await FindAsync(characterId, questIndex);
        if (quest is null || quest.State == QuestState.Completed)
        {
            return false;
        }

        db.Quests.Remove(quest);
        await db.SaveChangesAsync();

        return true;
    }

    /// <summary>
    /// Failed row (phasing fight left through the exit door, escort failed): the current row's progress back to its
    /// start. Only an in-progress row can fail: a Completable row (objective done, waiting for the client's turn-in) or
    /// a Completed quest is never undone (the exit door after a won phasing fight also reports a failure).
    /// </summary>
    public async Task ResetAsync(long characterId, int questIndex)
    {
        var quest = await FindAsync(characterId, questIndex);
        if (quest is null || quest.State != QuestState.InProgress)
        {
            return;
        }

        var definition = table.Get(questIndex);

        quest.CurrentCount = definition is null ? 0 : definition.RowStart(definition.RowAt(quest.CurrentCount));
        quest.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Story quest phase failed (END_PHASING_QUEST success 0, or the start answered 111): the client rebuilds the quest at
    /// row 0 / counter 0 and teleports to that row's PhaseExitCoordinate; mirror it. Sends nothing (an UPDATE_QUEST would
    /// make the client run the row twice); the caller re-arms the arrival targets. Only an in-progress quest restarts: a
    /// Completable row (objective done, waiting for the turn-in) or a Completed quest is never undone.
    /// </summary>
    public async Task<bool> RestartAsync(long characterId, int questIndex)
    {
        var quest = await FindAsync(characterId, questIndex);
        if (quest is null || quest.State != QuestState.InProgress)
        {
            return false;
        }

        // The first row always starts at counter 0.
        quest.CurrentCount = 0;
        quest.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync();

        return true;
    }

    /// <summary>
    /// Whether a turn-in may complete the quest: a main story quest is completed on the client's word (its rows are
    /// client driven); any other quest (side quest, mission, request, Mystery quest) only once its objective is done.
    /// </summary>
    public async Task<bool> MayHandInAsync(long characterId, int questIndex)
    {
        if (table.Get(questIndex) is not { } definition || definition.QuestType == QuestTable.MainQuestType)
        {
            return true;
        }

        return await IsObjectiveDoneAsync(characterId, questIndex);
    }

    /// <summary>
    /// True when the step's objectives are all done (Completable, or the counter reached the requirement).
    /// </summary>
    public async Task<bool> IsObjectiveDoneAsync(long characterId, int questIndex)
    {
        var quest = await FindAsync(characterId, questIndex);
        var definition = table.Get(questIndex);

        if (quest is null || definition is null || quest.State == QuestState.Completed)
        {
            return false;
        }

        return quest.State == QuestState.Completable || quest.CurrentCount >= definition.RequiredCount;
    }
}
