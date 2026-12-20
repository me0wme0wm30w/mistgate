using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Party;

/// <summary>
/// CLIENT_GAME_REQUEST_CALL_PARTY_MEMBER -> leader summons: every other member gets
/// GAME_CLIENT_CALL_PARTY_MEMBER_TO_LEADER_POSITION.
/// </summary>
[Packet(PacketType.ClientGameRequestCallPartyMember)]
public sealed class RequestCallPartyMemberHandler(PartyService party, PresenceService presence)
    : PacketHandler<_packet_c_request_call_party_member>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_request_call_party_member req)
    {
        if (presence.Me(ctx) is not { } me) return;
        if (await party.MineAsync(me, leaderOnly: true, expectedUid: (long)req.PartyUid) is not { } myParty) return;

        await party.Registry.BroadcastAsync(
            myParty,
            PacketType.GameClientCallPartyMemberToLeaderPosition,
            member => new _packet_s_call_party_member_to_leader_position
            {
                ReceiveUserUid = (ulong)member.CharacterId,
                LeaderStageId = me.StageId,
                LeaderPosition = me.Position.Clone(),
            },
            exceptId: me.CharacterId);
    }
}
