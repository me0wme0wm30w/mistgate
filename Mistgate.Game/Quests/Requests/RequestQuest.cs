namespace Mistgate.Game.Quests.Requests;

/// <summary>
/// One QUEST_REQUEST row beyond its mission and rewards (those are the request's QuestDef) and its instant completion
/// cost (<see cref="QuestImmediateCostRegistry"/>): its index inside the request, the stage it is accepted in (its
/// region) and what makes it known.
/// </summary>
public sealed record RequestQuest(
    int RequestId,
    int RequestIndex,
    int AcceptStageId,
    RequestOpenCondition OpenCondition,
    long OpenValue)
{
    /// <summary>
    /// How other rows name this request: RequestId + RequestIndex (open conditions of requests and Mystery quests).
    /// </summary>
    public long Key => RequestId + (long)RequestIndex;
}
