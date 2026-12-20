using Mistgate.Domain.Quests;
using Mistgate.Game.Guilds.Coop;
using Mistgate.Game.Quests;
using Mistgate.Game.Quests.Requests;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Quest;

/// <summary>
/// CLIENT_GAME_COMMIT_SUBQUEST {QuestIndex}: turn a side quest in (rewards) -> GAME_CLIENT_COMMIT_SUBQUEST state
/// Completed; a guild cooperative mission -> GAME_CLIENT_ENDQUEST_COOPERATION (rewards, clear counts, guild points); a
/// request quest -> GAME_CLIENT_ENDQUEST_REQUEST (rewards). A side quest that cannot be handed in yet is refused with
/// QUESTDAILY_NOT_CLEAR ("You have not completed it yet."). A side quest's rewards follow the reply (<see cref="QuestRewardPush"/>).
/// </summary>
[Packet(PacketType.ClientGameCommitSubquest)]
public sealed class CommitSubquestHandler(
    QuestService quests,
    QuestLogService questLog,
    GuildCoopQuestService coopMissions,
    RequestQuestRegistry requests,
    RequestQuestService requestQuests) : PacketHandler<CLIENT_GAME_COMMIT_SUBQUEST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_COMMIT_SUBQUEST req)
    {
        if (coopMissions.IsMission(req.QuestIndex))
        {
            await TurnInCoopMissionAsync(ctx, req.QuestIndex);
            return;
        }

        if (requests.IsRequest(req.QuestIndex))
        {
            if (ctx.Session.CharacterId is { } requester)
            {
                await requestQuests.TurnInAsync(ctx, requester, req.QuestIndex);
            }

            return;
        }

        var completion = ctx.Session.CharacterId is { } characterId
            ? await CompleteIfDoneAsync(ctx, characterId, req.QuestIndex)
            : null;

        var reply = new GAME_CLIENT_COMMIT_SUBQUEST
        {
            QuestIndex = req.QuestIndex,
            Result = completion is not null ? 0 : (int)PacketError.QuestdailyNotClear,
            State = (int)QuestState.Completed,
        };
        await ctx.SendAsync(reply);

        // the reply carries no rewards: the gold, currency and items granted follow on their own
        if (completion is not null)
        {
            await QuestRewardPush.SendAsync(ctx, completion);
        }
    }

    /// <summary>Official behaviour: a side quest or mission can only be handed in once its objective is done.</summary>
    private async Task<QuestEndResult?> CompleteIfDoneAsync(PacketContext ctx, long characterId, int questIndex)
    {
        if (!await questLog.IsObjectiveDoneAsync(characterId, questIndex))
        {
            return null;
        }

        return await quests.CompleteAsync(ctx, characterId, questIndex, pushEnd: false);
    }

    private async Task TurnInCoopMissionAsync(PacketContext ctx, int missionId)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var reply = await coopMissions.TurnInAsync(characterId, missionId);
        await ctx.SendAsync(PacketType.GameClientEndquestCooperation, reply);
    }
}
