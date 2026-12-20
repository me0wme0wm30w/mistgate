using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_CHARACTER_EVENT_PASS_DATA -> event pass progress counters (ContentProgress ep: key = user event,
/// value = flags).
/// </summary>
[Packet(PacketType.ClientGameCharacterEventPassData)]
public sealed class CharacterEventPassDataHandler(ContentProgressService content)
    : PacketHandler<CLIENT_GAME_CHARACTER_EVENT_PASS_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_EVENT_PASS_DATA req)
    {
        var reply = new GAME_CLIENT_CHARACTER_EVENT_PASS_DATA();

        if (ctx.Session.CharacterId is { } characterId)
        {
            var missions = await content.ListAsync(characterId, ContentKinds.EventPassMission);

            reply.CharacterEventPassDataList.AddRange(missions.Select(mission => new _character_event_pass_data_info
            {
                EventPassDataId = (int)mission.Key,
                Count = mission.Value,
            }));
        }

        await ctx.SendAsync(PacketType.GameClientCharacterEventPassData, reply);
    }
}
