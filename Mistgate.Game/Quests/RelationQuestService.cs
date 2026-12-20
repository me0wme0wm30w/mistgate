using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Quests;
using Mistgate.GameData;
using Mistgate.Game.Quests.Requests;
using Mistgate.GameData.Quests;
using Mistgate.Persistence;

namespace Mistgate.Game.Quests;

/// <summary>
/// Mystery (relation) quests (QUEST_RELATION): a relation quest is accepted under its RelationId once its first step's
/// open condition holds: none (0), another relation quest finished (1, OpenConditionId = RelationId) or a mission
/// finished (3, OpenConditionId = MissionId) or a request quest finished (2, OpenConditionId = RequestId + RequestIndex,
/// the way request rows name each other).
/// </summary>
public sealed class RelationQuestService(GameDbContext db, GameTables data, RequestQuestRegistry requests)
{
    private const int OpenAlways = 0;
    private const int OpenAfterRelation = 1;
    private const int OpenAfterRequest = 2;
    private const int OpenAfterMission = 3;

    public static bool IsRelation(QuestDef? quest) => quest?.QuestType == QuestTable.RelationQuestType;

    /// <summary>Whether the character may take the relation quest <paramref name="relationId"/> now.</summary>
    public async Task<bool> CanAcceptAsync(long characterId, int relationId)
    {
        var firstStep = data.Table("QUEST_RELATION").Where("RelationId", relationId)
            .MinBy(row => row.Int("RelationQuestStep"));
        if (firstStep is null)
        {
            return false;
        }

        var condition = firstStep.Int("OpenConditionType");
        var requiredQuest = firstStep.Int("OpenConditionId");

        return condition switch
        {
            OpenAlways => true,
            OpenAfterRelation or OpenAfterMission => await FinishedAsync(characterId, requiredQuest),
            OpenAfterRequest => requests.ByKey(requiredQuest) is { } request
                && await FinishedAsync(characterId, request.RequestId),
            _ => false,
        };
    }

    /// <summary>Whether every quest of <paramref name="questIndexes"/> is finished.</summary>
    public async Task<bool> FinishedAsync(long characterId, params int[] questIndexes)
    {
        var finished = await db.Quests
            .AsNoTracking()
            .Where(quest => quest.CharacterId == characterId
                && questIndexes.Contains(quest.QuestIndex)
                && quest.State == QuestState.Completed)
            .Select(quest => quest.QuestIndex)
            .Distinct()
            .CountAsync();

        return finished == questIndexes.Distinct().Count();
    }
}
