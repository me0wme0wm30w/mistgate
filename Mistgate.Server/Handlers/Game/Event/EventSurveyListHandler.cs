using Mistgate.Game.UserEvents;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Event;

/// <summary>
/// CLIENT_GAME_EVENT_SURVEY_LIST -> GAME_CLIENT_EVENT_SURVEY_LIST: EVENT_SURVEY events with own completed step.
/// </summary>
[Packet(PacketType.ClientGameEventSurveyList)]
public sealed class EventSurveyListHandler(EventSurveyService surveys) : PacketHandler<CLIENT_GAME_EVENT_SURVEY_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_EVENT_SURVEY_LIST req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var reply = new GAME_CLIENT_EVENT_SURVEY_LIST { Result = 0 };
        foreach (var surveyEventId in surveys.SurveyEvents)
        {
            reply.EventInfoList.Add(await surveys.SurveyViewAsync(characterId, surveyEventId));
        }

        await ctx.SendAsync(PacketType.GameClientEventSurveyList, reply);
    }
}
