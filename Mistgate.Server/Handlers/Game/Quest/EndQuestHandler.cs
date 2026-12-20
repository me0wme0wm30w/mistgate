using Mistgate.Game.Quests;
using Mistgate.Game.Quests.Requests;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Quest;

/// <summary>
/// CLIENT_GAME_END_QUEST {QuestIndex}: client turns a step in -> GAME_CLIENT_END_QUEST with rewards + next step; any
/// quest but a main story one only once its objective is done. A request quest is handed in as a request ->
/// GAME_CLIENT_ENDQUEST_REQUEST.
/// </summary>
[Packet(PacketType.ClientGameEndQuest)]
public sealed class EndQuestHandler(
    QuestService quests,
    RequestQuestRegistry requests,
    RequestQuestService requestQuests) : PacketHandler<_packet_c_endQuest>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_endQuest req)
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
