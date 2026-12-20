using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Quests;
using Mistgate.Game.Quests;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_QUEST_RELATION_DATA -> relation (NPC episode) quests: CharacterQuest rows of the relation quest type,
/// active ones with their current step (State = step + 1, Count inside the step, as while playing) and finished
/// indexes, and the episode rewards already claimed.
/// </summary>
[Packet(PacketType.ClientGameQuestRelationData)]
public sealed class QuestRelationDataHandler(GameDbContext db, QuestLogService questLog, RelationRewardService episodes)
    : PacketHandler<CLIENT_GAME_QUEST_RELATION_DATA>
{
    /// <summary>quest_type used for relation quests.</summary>
    public const int RelationQuestType = RelationRewardService.RelationQuestType;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_QUEST_RELATION_DATA req)
    {
        var reply = new GAME_CLIENT_QUEST_RELATION_DATA();

        if (ctx.Session.CharacterId is { } characterId)
        {
            var quests = await db.Quests
                .AsNoTracking()
                .Where(quest => quest.CharacterId == characterId && quest.QuestType == RelationQuestType)
                .ToListAsync();

            foreach (var quest in quests)
            {
                if (quest.State == QuestState.Completed)
                {
                    reply.EndReleationIndexs.Add(quest.QuestIndex);
                    continue;
                }

                var wire = questLog.ToWire(quest);
                reply.RelationQuestInfos.Add(new _relation_quest_info
                {
                    Index = quest.QuestIndex,
                    State = wire.State,
                    Count = wire.CurrentCount,
                    Updatetime = (uint)new DateTimeOffset(quest.UpdatedAt, TimeSpan.Zero).ToUnixTimeSeconds(),
                });
            }

            var claimed = await episodes.ClaimedAsync(characterId);
            reply.RelationRewardQuestInfos.AddRange(claimed.Select(index => new _relation_reward_quest_info
            {
                EpisodeIndex = index,
            }));
        }

        await ctx.SendAsync(PacketType.GameClientQuestRelationData, reply);
    }
}
