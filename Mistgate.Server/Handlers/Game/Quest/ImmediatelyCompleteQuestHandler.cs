using Mistgate.Game.Quests;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Quest;

/// <summary>
/// CLIENT_GAME_IMMEDIATELY_COMPLETE_QUEST {QuestIndex}: complete a taken mission or request at once for its cost,
/// within the daily limit of its quest type -> GAME_CLIENT_IMMEDIATELY_COMPLETE_QUEST, then the quest's end
/// (<see cref="QuestImmediateService"/>). Other quests cannot be completed this way.
/// </summary>
[Packet(PacketType.ClientGameImmediatelyCompleteQuest)]
public sealed class ImmediatelyCompleteQuestHandler(QuestImmediateService immediate)
    : PacketHandler<CLIENT_GAME_IMMEDIATELY_COMPLETE_QUEST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_IMMEDIATELY_COMPLETE_QUEST req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        await immediate.CompleteAsync(ctx, characterId, req.QuestIndex);
    }
}
