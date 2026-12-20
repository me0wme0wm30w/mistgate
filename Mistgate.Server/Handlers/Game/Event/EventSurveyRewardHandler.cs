using Mistgate.Game.UserEvents;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Event;

/// <summary>
/// CLIENT_GAME_EVENT_SURVEY_REWARD {EventInfo, AnswerIdList} -> stores answers, grants the next survey step reward
/// -> GAME_CLIENT_EVENT_SURVEY_REWARD.
/// </summary>
[Packet(PacketType.ClientGameEventSurveyReward)]
public sealed class EventSurveyRewardHandler(EventSurveyService surveys)
    : PacketHandler<CLIENT_GAME_EVENT_SURVEY_REWARD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_EVENT_SURVEY_REWARD req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var eventId = req.EventInfo?.EventId ?? 0;
        var (result, bag) = await surveys.SurveyRewardAsync(characterId, eventId, req.AnswerIdList);

        var reply = new GAME_CLIENT_EVENT_SURVEY_REWARD
        {
            Result = result,
            EventInfo = await surveys.SurveyViewAsync(characterId, eventId),
        };
        reply.CostInfo.AddRange(bag.CostInfos);
        reply.ItemInfo.AddRange(bag.ItemViews);

        await ctx.SendAsync(PacketType.GameClientEventSurveyReward, reply);
    }
}
