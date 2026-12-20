using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Party;

/// <summary>
/// CLIENT_GAME_PARTY_INVITE_REPLY -> accept: PARTY_JOIN / PARTY_MEMBER_ENTER; refuse: NOTIFY_PARTY_INVITE_REFUSE to the
/// inviter.
/// </summary>
[Packet(PacketType.ClientGamePartyInviteReply)]
public sealed class PartyInviteReplyHandler(PartyService party, PresenceService presence)
    : PacketHandler<_packet_c_party_invite_reply>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_party_invite_reply req)
    {
        if (presence.Me(ctx) is not { } me) return;

        await party.ReplyInviteAsync(me, (long)req.RequestUserUid, (long)req.RequestPartyUid, req.RequestResult);
    }
}
