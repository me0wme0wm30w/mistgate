using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Party;

/// <summary>
/// CLIENT_GAME_REQUEST_PARTY_ENTER -> joins a free-enter party directly, otherwise asks the leader
/// (WORLD_CLIENT_REQUEST_PARTY_ENTER_AGREE).
/// </summary>
[Packet(PacketType.ClientGameRequestPartyEnter)]
public sealed class RequestPartyEnterHandler(PartyService party, PresenceService presence)
    : PacketHandler<CLIENT_GAME_REQUEST_PARTY_ENTER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQUEST_PARTY_ENTER req)
    {
        if (presence.Me(ctx) is not { } me) return;

        await party.RequestEnterAsync(me, (long)req.RequestPartyUid, req.Password);
    }
}
