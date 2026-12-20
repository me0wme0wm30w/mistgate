using Mistgate.Game.Quests;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Quest;

/// <summary>CLIENT_GAME_QUEST_NPC_TALK {quest_index}: "talk to NPC" objective done -> progress.</summary>
[Packet(PacketType.ClientGameQuestNpcTalk)]
public sealed class QuestNpcTalkHandler(QuestService quests) : PacketHandler<CLIENT_GAME_QUEST_NPC_TALK>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_QUEST_NPC_TALK req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        await quests.ProgressAsync(ctx, characterId, req.QuestIndex);
    }
}
