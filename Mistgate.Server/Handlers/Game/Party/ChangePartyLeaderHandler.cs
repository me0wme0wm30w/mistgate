using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Party;

/// <summary>CLIENT_GAME_CHANGE_PARTY_LEADER -> GAME_CLIENT_CHANGE_PARTY_LEADER_RESULT to every member.</summary>
[Packet(PacketType.ClientGameChangePartyLeader)]
public sealed class ChangePartyLeaderHandler(PartyService party, PresenceService presence)
    : PacketHandler<_packet_c_change_party_leader>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_change_party_leader req)
    {
        if (presence.Me(ctx) is not { } me) return;
        if (await party.MineAsync(me, leaderOnly: true) is not { } myParty) return;

        await party.ChangeLeaderAsync(myParty, me, (long)req.NextLeaderUid);
    }
}
