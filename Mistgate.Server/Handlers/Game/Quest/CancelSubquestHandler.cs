using Mistgate.Game.Guilds.Coop;
using Mistgate.Game.Quests;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Quest;

/// <summary>
/// CLIENT_GAME_CANCEL_SUBQUEST {QuestIndex}: abandon a side quest or a guild cooperative mission ->
/// GAME_CLIENT_CANCEL_SUBQUEST. A quest that is not in progress is refused with WARP_NOT_DOING_QUEST ("The quest is not
/// in progress.").
/// </summary>
[Packet(PacketType.ClientGameCancelSubquest)]
public sealed class CancelSubquestHandler(QuestLogService quests, GuildCoopQuestService coopMissions)
    : PacketHandler<CLIENT_GAME_CANCEL_SUBQUEST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CANCEL_SUBQUEST req)
    {
        var cancelled = ctx.Session.CharacterId is { } characterId && await CancelAsync(characterId, req.QuestIndex);

        var reply = new GAME_CLIENT_CANCEL_SUBQUEST
        {
            QuestIndex = req.QuestIndex,
            Result = cancelled ? 0 : (int)PacketError.WarpNotDoingQuest,
        };
        await ctx.SendAsync(reply);
    }

    private Task<bool> CancelAsync(long characterId, int questIndex)
    {
        return coopMissions.IsMission(questIndex)
            ? coopMissions.CancelAsync(characterId, questIndex)
            : quests.CancelAsync(characterId, questIndex);
    }
}
