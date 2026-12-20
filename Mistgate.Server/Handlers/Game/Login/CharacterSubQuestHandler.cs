using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Quests;
using Mistgate.Game.Characters;
using Mistgate.Game.Guilds.Coop;
using Mistgate.Game.Quests;
using Mistgate.Game.Quests.Requests;
using Mistgate.GameData.Quests;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_CHARACTER_SUB_QUEST -> side quests (every quest row whose quest_type is neither the main line, a Mystery
/// nor a request quest): active ones with progress and the indexes of finished ones; the request quests (known, taken,
/// finished); today's instant completions of missions and requests; plus the guild cooperative missions: every taken mission with its clear
/// counts, the open ones with their progress and the cleared ones by index.
/// </summary>
[Packet(PacketType.ClientGameCharacterSubQuest)]
public sealed class CharacterSubQuestHandler(
    GameDbContext db,
    GuildCoopQuestService coopMissions,
    RequestQuestService requestQuests,
    QuestImmediateService immediate)
    : PacketHandler<CLIENT_GAME_CHARACTER_SUB_QUEST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_SUB_QUEST req)
    {
        var reply = new GAME_CLIENT_CHARACTER_SUB_QUEST { IsEnd = true };

        if (ctx.Session.CharacterId is { } characterId)
        {
            var quests = await db.Quests
                .AsNoTracking()
                .Where(quest => quest.CharacterId == characterId
                    && quest.QuestType != CharacterService.MainQuestType
                    && quest.QuestType != QuestTable.RelationQuestType
                    && quest.QuestType != QuestTable.RequestQuestType)
                .ToListAsync();

            foreach (var quest in quests)
            {
                if (quest.State == QuestState.Completed)
                {
                    reply.EndSubquestIndexs.Add(quest.QuestIndex);
                    continue;
                }

                reply.SubquestIndexs.Add(quest.QuestIndex);
                reply.ActiveQuestinfos.Add(new _character_quest
                {
                    QuestIndex = quest.QuestIndex,
                    State = (int)quest.State,
                    CurrentCount = quest.CurrentCount,
                    QuestType = quest.QuestType,
                });
            }

            await requestQuests.FillAsync(ctx, characterId, reply);
            reply.ImmediatelyCompleteInfos.AddRange(await immediate.InfosAsync(characterId));
            await AddCoopMissionsAsync(characterId, reply);
        }

        await ctx.SendAsync(PacketType.GameClientCharacterSubQuest, reply);
    }

    private async Task AddCoopMissionsAsync(long characterId, GAME_CLIENT_CHARACTER_SUB_QUEST reply)
    {
        var missions = await coopMissions.ListAsync(characterId);

        reply.CooperationQuestInfos.AddRange(missions.Select(GuildCoopQuestService.ToInfo));
        reply.EndCoopquestIndexs.AddRange(missions
            .Where(mission => mission.State == QuestState.Completed)
            .Select(mission => mission.MissionId));

        reply.ActiveQuestinfos.AddRange(missions
            .Where(mission => mission.State is QuestState.InProgress or QuestState.Completable)
            .Select(mission => new _character_quest
            {
                QuestIndex = mission.MissionId,
                State = (int)mission.State,
                CurrentCount = mission.Count,
                QuestType = mission.QuestType,
            }));
    }
}
