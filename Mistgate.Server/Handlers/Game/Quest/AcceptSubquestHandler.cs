using Mistgate.Domain.Quests;
using Mistgate.Game.Guilds.Coop;
using Mistgate.Game.Quests;
using Mistgate.Game.Quests.Requests;
using Mistgate.GameData.Quests;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Quest;

/// <summary>
/// CLIENT_GAME_ACCEPT_SUBQUEST {QuestIndex, QuestType}: take a side quest -> GAME_CLIENT_ADD_SUBQUEST (tracked), a
/// Mystery (relation) quest whose open condition holds -> GAME_CLIENT_ADD_RELATION_QUEST, a known request quest ->
/// GAME_CLIENT_ADD_QUEST_REQUEST (state 1; the request in progress is abandoned first), or a guild cooperative mission
/// from the guild board -> GAME_CLIENT_ADD_QUEST_COOPERATION.
/// </summary>
[Packet(PacketType.ClientGameAcceptSubquest)]
public sealed class AcceptSubquestHandler(
    QuestLogService quests,
    QuestTable table,
    RelationQuestService relations,
    GuildCoopQuestService coopMissions,
    RequestQuestRegistry requests,
    RequestQuestService requestQuests)
    : PacketHandler<CLIENT_GAME_ACCEPT_SUBQUEST>
{
    private const int Tracked = 1;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ACCEPT_SUBQUEST req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        if (coopMissions.IsMission(req.QuestIndex))
        {
            await AcceptCoopMissionAsync(ctx, characterId, req);
            return;
        }

        if (requests.IsRequest(req.QuestIndex))
        {
            await requestQuests.AcceptAsync(ctx, characterId, req.QuestIndex);
            return;
        }

        if (RelationQuestService.IsRelation(table.Get(req.QuestIndex)))
        {
            await AcceptRelationAsync(ctx, characterId, req.QuestIndex);
            return;
        }

        if (!await quests.AcceptAsync(characterId, req.QuestIndex, req.QuestType)) return;

        var added = new GAME_CLIENT_ADD_SUBQUEST { QuestIndex = req.QuestIndex, Tracker = Tracked };
        await ctx.SendAsync(PacketType.GameClientAddSubquest, added);
    }

    private async Task AcceptRelationAsync(PacketContext ctx, long characterId, int relationId)
    {
        if (!await relations.CanAcceptAsync(characterId, relationId)
            || !await quests.AcceptAsync(characterId, relationId, QuestTable.RelationQuestType))
        {
            return;
        }

        await ctx.SendAsync(PacketType.GameClientAddRelationQuest, new GAME_CLIENT_ADD_RELATION_QUEST { QuestIndex = relationId });
    }

    private async Task AcceptCoopMissionAsync(PacketContext ctx, long characterId, CLIENT_GAME_ACCEPT_SUBQUEST req)
    {
        var refusal = await coopMissions.AcceptAsync(characterId, req.QuestIndex, req.QuestType);
        if (refusal is not null)
        {
            ctx.Log.LogInformation(
                "coop mission: {Char} cannot take {Mission}: {Reason}", characterId, req.QuestIndex, refusal);
            return;
        }

        var added = new GAME_CLIENT_ADD_QUEST_COOPERATION
        {
            QuestIndex = req.QuestIndex,
            State = (int)QuestState.InProgress,
        };
        await ctx.SendAsync(PacketType.GameClientAddQuestCooperation, added);
    }
}
