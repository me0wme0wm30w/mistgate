using Mistgate.Game.Quests;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Quest;

/// <summary>
/// CLIENT_GAME_START_QUEST {QuestIndex}: the client acknowledges a step it was given. Steps are started server-side
/// (ADD_QUEST_REQUEST on the previous step's completion), so this only acknowledges.
/// </summary>
[Packet(PacketType.ClientGameStartQuest)]
public sealed class StartQuestHandler(QuestLogService quests) : PacketHandler<_packet_c_startQuest>
{
    private const int FirstRowState = 1;

    /// <summary>
    /// Echo the quest's current row (state = row + 1) so a multi-row quest is not restarted at row 0.
    /// </summary>
    public override async Task HandleAsync(PacketContext ctx, _packet_c_startQuest req)
    {
        var state = ctx.Session.CharacterId is { } characterId
            ? await quests.WireStateAsync(characterId, req.QuestIndex)
            : FirstRowState;

        var update = new _packet_s_update_quest { QuestIndex = req.QuestIndex, State = state };
        await ctx.SendAsync(PacketType.GameClientUpdateQuest, update);
    }
}
