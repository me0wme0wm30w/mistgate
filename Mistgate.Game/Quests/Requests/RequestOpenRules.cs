using Mistgate.Domain.Quests;
using Mistgate.GameData.Quests;

namespace Mistgate.Game.Quests.Requests;

/// <summary>
/// Whether a request quest's open condition holds for a character. Conditions on an event (item used, object gathered,
/// monster killed) hold once the event made the request known; a request already known stays known.
/// </summary>
public sealed class RequestOpenRules(RequestQuestRegistry requests, QuestTable table)
{
    /// <summary>Mystery open values are RelationId + step; relation ids are whole hundreds.</summary>
    private const int RelationStepRange = 100;

    public bool IsOpen(RequestQuest request, RequestFacts facts)
    {
        if (facts.Found.Contains(request.RequestId))
        {
            return true;
        }

        var value = request.OpenValue;

        return request.OpenCondition switch
        {
            RequestOpenCondition.None => true,
            RequestOpenCondition.Level => facts.Level >= value,
            RequestOpenCondition.MainQuest or RequestOpenCondition.Mission => facts.Finished(value),
            RequestOpenCondition.StageEntered => facts.StageId == value,
            RequestOpenCondition.RelationStep => RelationStepDone(facts, value),
            RequestOpenCondition.Request => requests.ByKey(value) is { } previous && facts.Finished(previous.RequestId),
            _ => false,
        };
    }

    /// <summary>
    /// Step N (1-based, the N-th row in RelationQuestStep order) of a Mystery quest is done once the quest is finished
    /// or has moved past that row.
    /// </summary>
    private bool RelationStepDone(RequestFacts facts, long value)
    {
        var relationId = (int)(value - value % RelationStepRange);
        var step = (int)(value % RelationStepRange);

        if (!facts.Quests.TryGetValue(relationId, out var quest) || table.Get(relationId) is not { } relation)
        {
            return false;
        }

        if (quest.State == QuestState.Completed)
        {
            return true;
        }

        var row = QuestLogService.CurrentRow(relation, quest);
        var rowsDone = quest.State == QuestState.Completable ? row + 1 : row;

        return rowsDone >= step;
    }
}
