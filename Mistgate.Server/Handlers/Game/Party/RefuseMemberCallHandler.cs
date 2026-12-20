using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Party;

/// <summary>CLIENT_GAME_REFUSE_MEMBER_CALL -> the leader gets GAME_CLIENT_NOTIFY_REFUSE_MEMBER_CALL.</summary>
[Packet(PacketType.ClientGameRefuseMemberCall)]
public sealed class RefuseMemberCallHandler(PartyService party, PresenceService presence)
    : PacketHandler<_packet_c_refuse_member_call>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_refuse_member_call req)
    {
        if (presence.Me(ctx) is not { } me) return;
        if (await party.MineAsync(me, expectedUid: (long)req.PartyUid) is not { } myParty) return;
        if (presence.Online(myParty.LeaderId) is not { } leader) return;

        var notice = new _packet_s_notify_refuse_member_call
        {
            ReceiveUserUid = (ulong)leader.CharacterId,
            RefuseUserUid = (ulong)me.CharacterId,
        };
        await presence.SendAsync(leader, PacketType.GameClientNotifyRefuseMemberCall, notice);
    }
}
