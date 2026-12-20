using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Party;

/// <summary>
/// CLIENT_GAME_PARTY_INVITE -> GAME_CLIENT_PARTY_INVITE_REQUEST to the target (a party is created for the inviter if
/// needed).
/// </summary>
[Packet(PacketType.ClientGamePartyInvite)]
public sealed class PartyInviteHandler(PartyService party, PresenceService presence)
    : PacketHandler<_packet_c_party_invite>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_party_invite req)
    {
        if (presence.Me(ctx) is not { } me) return;

        await party.InviteAsync(me, (long)req.InviteUserUid, req.IsAllInvite, req.DungeonAutoStart, req.BattleTeam);
    }
}
