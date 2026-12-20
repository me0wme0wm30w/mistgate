using Mistgate.Game.Quests;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Quest;

/// <summary>
/// CLIENT_GAME_QUEST_MOVE_POS {dest_loc, quest_index}: the client moved the player for a quest (script PCWARP etc.) ->
/// arrival check at the new position.
/// </summary>
[Packet(PacketType.ClientGameQuestMovePos)]
public sealed class QuestMovePosHandler(QuestService quests) : PacketHandler<CLIENT_GAME_QUEST_MOVE_POS>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_QUEST_MOVE_POS req)
    {
        if (ctx.Session.CharacterId is not { } characterId || req.DestLoc is not { } destination) return;

        await quests.CheckArrivalAsync(ctx, characterId, destination.X, destination.Y);
    }
}
