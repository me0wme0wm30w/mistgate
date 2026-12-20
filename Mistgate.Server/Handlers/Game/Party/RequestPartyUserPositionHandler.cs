using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Party;

/// <summary>
/// CLIENT_GAME_REQUEST_PARTY_USER_POSITION -> GAME_CLIENT_REQUEST_PARTY_USER_POSITION_RESULT with the member's stage
/// and position.
/// </summary>
[Packet(PacketType.ClientGameRequestPartyUserPosition)]
public sealed class RequestPartyUserPositionHandler(PartyService party, PresenceService presence)
    : PacketHandler<_packet_c_request_party_user_position>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_request_party_user_position req)
    {
        if (presence.Me(ctx) is not { } me) return;
        if (await party.MineAsync(me) is not { } myParty) return;

        var targetId = (long)req.TargetUserUid;
        if (myParty.Member(targetId) is null)
        {
            await party.ErrorAsync(me, PacketError.PartyNotInMember);
            return;
        }

        if (presence.Online(targetId) is not { } target)
        {
            await party.ErrorAsync(me, PacketError.PartyNotFindUser);
            return;
        }

        var reply = new _packet_s_request_party_leader_position_result
        {
            TargetUserUid = req.TargetUserUid,
            RequestUserUid = (ulong)me.CharacterId,
            PartyUid = (ulong)myParty.Uid,
            TargetStageId = target.StageId,
            TargetPosition = target.Position.Clone(),
        };
        await ctx.SendAsync(PacketType.GameClientRequestPartyUserPositionResult, reply);
    }
}
