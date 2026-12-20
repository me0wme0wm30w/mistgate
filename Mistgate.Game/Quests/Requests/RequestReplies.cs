using Mistgate.Domain.Quests;
using Mistgate.Protocol;

namespace Mistgate.Game.Quests.Requests;

/// <summary>The request quest replies: the end of a request (with its rewards) and an abandoned request.</summary>
public static class RequestReplies
{
    /// <summary>A hand-in before the objective is done: "You have not completed it yet."</summary>
    private const PacketError NotDone = PacketError.QuestdailyNotClear;

    /// <summary>GAME_CLIENT_ENDQUEST_REQUEST; <paramref name="result"/> null = the request could not be finished.</summary>
    public static GAME_CLIENT_ENDQUEST_REQUEST End(int requestId, QuestEndResult? result)
    {
        var end = new GAME_CLIENT_ENDQUEST_REQUEST
        {
            Index = requestId,
            State = (int)QuestState.Completed,
            Result = result is null ? (int)NotDone : 0,
        };

        if (result is not null)
        {
            end.CurrentLevel = result.Level;
            end.Exp = result.Exp;
            end.CostInfos.AddRange(result.Costs);
            end.RewardItem.AddRange(result.RewardItems);
        }

        return end;
    }

    public static GAME_CLIENT_CANCEL_SUBQUEST Abandoned(int requestId) => new() { QuestIndex = requestId, Result = 0 };
}
