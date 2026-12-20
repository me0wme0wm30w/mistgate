namespace Mistgate.Game.Quests.Requests;

/// <summary>
/// QUEST_REQUEST.RequestOpenCondition (the same values as QUESTOPEN_CONDITION.OpenConditionType): what makes a request
/// quest known to the player, with RequestOpenConditionValue naming the level, quest, mission, stage, Mystery step,
/// request, item, object or monster.
/// </summary>
public enum RequestOpenCondition
{
    /// <summary>No condition: known from the start.</summary>
    None = 0,

    /// <summary>Character level at least the value.</summary>
    Level = 1,

    /// <summary>Main story quest (QUEST_0xx QuestId) finished.</summary>
    MainQuest = 3,

    /// <summary>Mission (QUEST_MISSION MissionId) finished.</summary>
    Mission = 4,

    /// <summary>The player entered the stage (STAGE id).</summary>
    StageEntered = 5,

    /// <summary>Mystery step finished: RelationId + RelationQuestStep.</summary>
    RelationStep = 6,

    /// <summary>Request finished: RequestId + RequestIndex.</summary>
    Request = 9,

    /// <summary>Item of this ITEM.UseId used (its description says reading it reveals the request).</summary>
    ItemUsed = 91,

    /// <summary>World object of this OBJECT id gathered.</summary>
    ObjectGathered = 92,

    /// <summary>Monster of this MONSTER id killed.</summary>
    MonsterKilled = 93,
}
