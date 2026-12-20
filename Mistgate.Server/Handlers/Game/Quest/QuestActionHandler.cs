using Mistgate.Game.Quests;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Quest;

/// <summary>
/// CLIENT_GAME_QUEST_ACTION {quest_index, action}: the client reports progress on the current step (script played,
/// cinematic done, objective reached). -> GAME_CLIENT_QUEST_ACTION_RESULT, then progress (auto turn-in when complete).
/// </summary>
[Packet(PacketType.ClientGameQuestAction)]
public sealed class QuestActionHandler(QuestService quests) : PacketHandler<_packet_c_quest_action>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_quest_action req)
    {
        await ctx.SendAsync(new GAME_CLIENT_QUEST_ACTION_RESULT { QuestIndex = req.QuestIndex, Result = 0 });

        if (ctx.Session.CharacterId is { } characterId)
        {
            await quests.ActionAsync(ctx, characterId, req.QuestIndex, req.Action, req.Flag);
        }
    }
}
