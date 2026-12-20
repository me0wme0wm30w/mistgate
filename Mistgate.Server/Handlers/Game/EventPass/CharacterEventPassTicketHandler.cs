using Mistgate.Domain.Content;
using Mistgate.Game.Passes;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.EventPass;

/// <summary>
/// CLIENT_GAME_CHARACTER_EVENT_PASS_TICKET (no own reply) -> pushes GAME_CLIENT_CHARACTER_EVENT_PASS_MISSION_CLEAR_DATA
/// with owned passes and cleared missions.
/// </summary>
[Packet(PacketType.ClientGameCharacterEventPassTicket)]
public sealed class CharacterEventPassTicketHandler(PassService passes)
    : PacketHandler<CLIENT_GAME_CHARACTER_EVENT_PASS_TICKET>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_EVENT_PASS_TICKET req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var dates = await passes.EventDatesAsync(characterId);
        var current = dates.FirstOrDefault();

        var reply = new GAME_CLIENT_CHARACTER_EVENT_PASS_MISSION_CLEAR_DATA
        {
            Order = 1,
            CharacterEventPass = current?.CharacterEventPass ?? 0,
            CharacterEventPass2 = current?.CharacterEventPass2 ?? 0,
            MissionStartTime = current?.EventPassStartTime ?? 0,
            MissionEndTime = current?.EventPassEndTime ?? 0,
        };
        var cleared = await passes.ClearedAsync(characterId, PassService.Event);
        reply.CharacterEventPassCompleteList.AddRange(cleared.Select(CompleteInfo));
        reply.CharacterEventPassDateList.AddRange(dates);

        await ctx.SendAsync(PacketType.GameClientCharacterEventPassMissionClearData, reply);
    }

    private static _character_event_pass_mission_complete_info CompleteInfo(ContentProgress mission) => new()
    {
        EventPassMissionId = (int)mission.Key,
        EventPassUserEventId = (int)mission.Value2,
        EventPassGroupType = PassService.EventPassGroupType,
    };
}
