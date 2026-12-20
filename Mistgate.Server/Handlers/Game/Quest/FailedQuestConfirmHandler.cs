using Mistgate.Game.Quests;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Quest;

/// <summary>
/// CLIENT_GAME_FAILED_QUEST_CONFIRM {QuestIndex}: player acknowledged a failed step -> progress reset so it can be
/// retried.
/// </summary>
[Packet(PacketType.ClientGameFailedQuestConfirm)]
public sealed class FailedQuestConfirmHandler(QuestLogService quests) : PacketHandler<_packet_c_failed_quest_confirm>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_failed_quest_confirm req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        await quests.ResetAsync(characterId, req.QuestIndex);
    }
}
