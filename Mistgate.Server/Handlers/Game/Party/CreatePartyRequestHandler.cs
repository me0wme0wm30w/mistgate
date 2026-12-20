using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Party;

/// <summary>CLIENT_GAME_CREATE_PARTY_REQUEST -> new party led by the caller; GAME_CLIENT_NOTIFY_CREATE_PARTY.</summary>
[Packet(PacketType.ClientGameCreatePartyRequest)]
public sealed class CreatePartyRequestHandler(PartyService party, PresenceService presence)
    : PacketHandler<_packet_c_create_party_request>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_create_party_request req)
    {
        if (presence.Me(ctx) is not { } me) return;

        await party.CreateAsync(me, req.CreatePartyAttribute, req.Password);
    }
}
