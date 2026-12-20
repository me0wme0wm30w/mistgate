using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Party;

/// <summary>
/// CLIENT_WORLD_REMOVE_PARTY -> leader disbands the party; every member gets PARTY_MEMBER_LEAVE_RESULT.
/// </summary>
[Packet(PacketType.ClientWorldRemoveParty)]
public sealed class RemovePartyHandler(PartyService party, PresenceService presence)
    : PacketHandler<CLIENT_WORLD_REMOVE_PARTY>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REMOVE_PARTY req)
    {
        if (presence.Me(ctx) is not { } me) return;

        var myParty = await party.MineAsync(me, leaderOnly: true, expectedUid: (long)req.RequestPartyUid);
        if (myParty is null) return;

        await party.Registry.DisbandAsync(myParty);
    }
}
