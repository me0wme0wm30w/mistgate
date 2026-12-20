using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Party;

/// <summary>
/// CLIENT_GAME_REQUEST_PARTY_LEAVE -> PARTY_MEMBER_LEAVE_RESULT to the leaver, NOTIFY_PARTY_MEMBER_LEAVE to the rest.
/// </summary>
[Packet(PacketType.ClientGameRequestPartyLeave)]
public sealed class RequestPartyLeaveHandler(PartyService party, PresenceService presence)
    : PacketHandler<_packet_c_request_party_leave>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_request_party_leave req)
    {
        if (presence.Me(ctx) is not { } me) return;
        if (await party.MineAsync(me) is not { } myParty) return;

        await party.Registry.LeaveAsync(myParty, me.CharacterId, PartyRegistry.LeaveReasonLeave);
    }
}
