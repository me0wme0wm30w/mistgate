using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Party;

/// <summary>
/// CLIENT_WORLD_WARP_PARTY_USER_MAGIC_SQUARE_ROOM -> summons a party member to the caller
/// (GAME_CLIENT_CALL_PARTY_MEMBER_TO_LEADER_POSITION).
/// </summary>
[Packet(PacketType.ClientWorldWarpPartyUserMagicSquareRoom)]
public sealed class WarpPartyUserMagicSquareRoomHandler(PartyService party, PresenceService presence)
    : PacketHandler<CLIENT_WORLD_WARP_PARTY_USER_MAGIC_SQUARE_ROOM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_WARP_PARTY_USER_MAGIC_SQUARE_ROOM req)
    {
        if (presence.Me(ctx) is not { } me) return;
        if (await party.MineAsync(me) is not { } myParty) return;

        var targetId = (long)req.TargetUid;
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

        var call = new _packet_s_call_party_member_to_leader_position
        {
            ReceiveUserUid = (ulong)target.CharacterId,
            LeaderStageId = me.StageId,
            LeaderPosition = me.Position.Clone(),
        };
        await presence.SendAsync(target, PacketType.GameClientCallPartyMemberToLeaderPosition, call);
    }
}
