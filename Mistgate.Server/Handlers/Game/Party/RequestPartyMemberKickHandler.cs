using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Party;

/// <summary>CLIENT_GAME_REQUEST_PARTY_MEMBER_KICK -> leader removes a member (who may not re-enter).</summary>
[Packet(PacketType.ClientGameRequestPartyMemberKick)]
public sealed class RequestPartyMemberKickHandler(PartyService party, PresenceService presence)
    : PacketHandler<_packet_c_request_party_member_kick>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_request_party_member_kick req)
    {
        if (presence.Me(ctx) is not { } me) return;
        if (await party.MineAsync(me, leaderOnly: true) is not { } myParty) return;

        await party.KickAsync(myParty, me, (long)req.KickUserUid);
    }
}
