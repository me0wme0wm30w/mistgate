using Mistgate.Domain.Quests;
using Mistgate.GameData.Quests;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.Quests;

/// <summary>
/// What a finished quest tells the player: GAME_CLIENT_END_QUEST answering its turn-in or GAME_CLIENT_ENDQUEST_REQUEST
/// when the server ends it (with the next story step), and GAME_CLIENT_ENDQUEST_RELATION for a Mystery (relation)
/// quest either way.
/// </summary>
internal static class QuestEndReplies
{
    /// <summary>A turn-in that could not be finished: "You have not completed it yet."</summary>
    private const int Failed = (int)PacketError.QuestdailyNotClear;

    /// <summary>The answer to a turn-in; <paramref name="result"/> null = the quest could not be finished.</summary>
    public static Task ReplyAsync(PacketContext ctx, QuestLogService questLog, int questIndex, QuestEndResult? result, bool relation)
    {
        if (relation)
        {
            return ctx.SendAsync(PacketType.GameClientEndquestRelation, Relation(questIndex, result));
        }

        var reply = new _packet_s_endQuest { Endquestindex = questIndex, Result = result is null ? Failed : 0 };
        if (result is not null)
        {
            reply.CurrentLevel = result.Level;
            reply.Exp = result.Exp;
            reply.QuestType = result.Quest.QuestType;
            reply.CostInfos.AddRange(result.Costs);
            reply.RewardItem.AddRange(result.RewardItems);

            if (result.Next is { } next)
            {
                reply.Questinfos.Add(questLog.ToWire(next));
            }
        }

        return ctx.SendAsync(PacketType.GameClientEndQuest, reply);
    }

    /// <summary>The server ended the quest itself.</summary>
    public static async Task PushAsync(PacketContext ctx, QuestLogService questLog, int questIndex, QuestEndResult result)
    {
        if (result.Quest.QuestType == QuestTable.RelationQuestType)
        {
            await ctx.SendAsync(PacketType.GameClientEndquestRelation, Relation(questIndex, result));
            return;
        }

        var end = new GAME_CLIENT_ENDQUEST_REQUEST
        {
            Index = questIndex,
            State = (int)QuestState.Completed,
            CurrentLevel = result.Level,
            Exp = result.Exp,
            Result = 0,
        };
        end.CostInfos.AddRange(result.Costs);
        end.RewardItem.AddRange(result.RewardItems);
        await ctx.SendAsync(end);

        if (result.Next is { } next)
        {
            var added = new GAME_CLIENT_ADD_QUEST_REQUEST { QuestIndex = next.QuestIndex, State = questLog.ToWire(next).State };
            await ctx.SendAsync(added);
        }
    }

    private static GAME_CLIENT_ENDQUEST_RELATION Relation(int questIndex, QuestEndResult? result)
    {
        var end = new GAME_CLIENT_ENDQUEST_RELATION
        {
            Index = questIndex,
            State = (int)QuestState.Completed,
            Result = result is null ? Failed : 0,
        };

        if (result is not null)
        {
            end.CurrentLevel = result.Level;
            end.Exp = result.Exp;
            end.CostInfos.AddRange(result.Costs);
            end.RewardItem.AddRange(result.RewardItems);
        }

        return end;
    }
}
