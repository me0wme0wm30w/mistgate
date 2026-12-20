using Mistgate.Game.Quests;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Quest;

/// <summary>
/// CLIENT_GAME_END_PHASING_QUEST {QuestIndex, Flag = phasing id, Success}: phasing part finished -> progress the step.
/// Success 0 (exit door / failed fight): the client deletes the story quest and rebuilds it at row 0, counter 0,
/// teleports to that row's PhaseExitCoordinate and runs the row again (its QUEST_ACTION 100 that follows is the row-0
/// MoveTo start); the server mirrors it with <see cref="QuestLogService.RestartAsync"/>, re-arms the arrival targets
/// and sends nothing. An exit once the objective is done (also Success 0) never undoes a Completable / Completed row.
/// </summary>
[Packet(PacketType.ClientGameEndPhasingQuest)]
public sealed class EndPhasingQuestHandler(QuestService quests, QuestLogService questLog)
    : PacketHandler<CLIENT_GAME_END_PHASING_QUEST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_END_PHASING_QUEST req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        if (req.Success != 0)
        {
            await quests.ProgressAsync(ctx, characterId, req.QuestIndex);
        }
        else if (await questLog.RestartAsync(characterId, req.QuestIndex))
        {
            await quests.RefreshArrivalsAsync(characterId);
        }
    }
}
