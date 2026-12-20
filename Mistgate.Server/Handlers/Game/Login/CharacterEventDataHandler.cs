using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_CHARACTER_EVENT_DATA -> user event progress counters (ContentProgress uevent: key = event, value = step).
/// </summary>
[Packet(PacketType.ClientGameCharacterEventData)]
public sealed class CharacterEventDataHandler(ContentProgressService content)
    : PacketHandler<CLIENT_GAME_CHARACTER_EVENT_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_EVENT_DATA req)
    {
        var reply = new GAME_CLIENT_CHARACTER_EVENT_DATA();

        if (ctx.Session.CharacterId is { } characterId)
        {
            var events = await content.ListAsync(characterId, ContentKinds.UserEvent);

            reply.CharacterEventDataList.AddRange(events.Select(userEvent => new _character_event_data_info
            {
                EventDataId = (int)userEvent.Key,
                Count = userEvent.Value,
            }));
        }

        await ctx.SendAsync(PacketType.GameClientCharacterEventData, reply);
    }
}
