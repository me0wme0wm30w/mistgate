using Mistgate.Game.Quests;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Quest;

/// <summary>
/// CLIENT_GAME_QUEST_TRACKER {quest_index, action = row MissionType, flag = row MissionTarget}: sent by the client
/// once its own tracker considers the current row's objective reached (craft,
/// manual unlock, labyrinth floor, play-data conditions). -> GAME_CLIENT_QUEST_TRACKER (only logged by the client),
/// then the row is completed like any other client-completed mission.
/// </summary>
[Packet(PacketType.ClientGameQuestTracker)]
public sealed class QuestTrackerHandler(QuestService quests) : PacketHandler<CLIENT_GAME_QUEST_TRACKER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_QUEST_TRACKER req)
    {
        await ctx.SendAsync(new GAME_CLIENT_QUEST_TRACKER { QuestIndex = req.QuestIndex, Result = 0 });

        if (ctx.Session.CharacterId is { } characterId)
        {
            await quests.TrackerAsync(ctx, characterId, req.QuestIndex, req.Action, req.Flag);
        }
    }
}
