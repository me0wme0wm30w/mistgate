using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_CHARACTER_EVENT_PASS_MISSION_CLEAR_DATA -> cleared event pass missions and owned event passes
/// (ContentProgress ep / ep.mission).
/// </summary>
[Packet(PacketType.ClientGameCharacterEventPassMissionClearData)]
public sealed class CharacterEventPassMissionClearDataHandler(ContentProgressService content)
    : PacketHandler<CLIENT_GAME_CHARACTER_EVENT_PASS_MISSION_CLEAR_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_EVENT_PASS_MISSION_CLEAR_DATA req)
    {
        var reply = new GAME_CLIENT_CHARACTER_EVENT_PASS_MISSION_CLEAR_DATA();

        if (ctx.Session.CharacterId is { } characterId)
        {
            var missions = await content.ListAsync(characterId, ContentKinds.EventPassMission);

            reply.CharacterEventPassCompleteList.AddRange(missions
                .Where(mission => mission.Value > 0)
                .Select(mission => new _character_event_pass_mission_complete_info
                {
                    EventPassMissionId = (int)mission.Key,
                    EventPassUserEventId = (int)mission.Value2,
                }));

            foreach (var pass in await content.ListAsync(characterId, ContentKinds.EventPass))
            {
                reply.CharacterEventPassDateList.Add(new _character_event_pass_date
                {
                    EventPassUserEventId = (int)pass.Key,
                    CharacterEventPass = (ulong)(pass.Value & 1),
                    CharacterEventPass2 = (ulong)((pass.Value >> 1) & 1),
                });
            }
        }

        await ctx.SendAsync(PacketType.GameClientCharacterEventPassMissionClearData, reply);
    }
}
