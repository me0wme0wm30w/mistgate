using Mistgate.Game.Quests;
using Mistgate.Game.Quests.Requests;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Quest;

/// <summary>
/// CLIENT_GAME_COMPLETE_QUEST {QuestIndex}: sent once the step's EndScript has played -> turn in, GAME_CLIENT_END_QUEST
/// with rewards + next step. A request quest is handed in instead (only once its objective is done) ->
/// GAME_CLIENT_ENDQUEST_REQUEST.
/// </summary>
[Packet(PacketType.ClientGameCompleteQuest)]
public sealed class CompleteQuestHandler(
    QuestService quests,
    RequestQuestRegistry requests,
    RequestQuestService requestQuests) : PacketHandler<_packet_c_completeQuest>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_completeQuest req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        if (requests.IsRequest(req.QuestIndex))
        {
            await requestQuests.TurnInAsync(ctx, characterId, req.QuestIndex);
            return;
        }

        await quests.TurnInAsync(ctx, characterId, req.QuestIndex);
    }
}
