using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Party;

/// <summary>
/// CLIENT_GAME_CHANGE_FREE_ENTER_PARTY -> leader toggles free entry; every member gets the refreshed
/// GAME_CLIENT_PARTY_INFO.
/// </summary>
[Packet(PacketType.ClientGameChangeFreeEnterParty)]
public sealed class ChangeFreeEnterPartyHandler(PartyService party, PresenceService presence)
    : PacketHandler<_packet_c_change_free_enter_party>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_change_free_enter_party req)
    {
        if (presence.Me(ctx) is not { } me) return;
        if (await party.MineAsync(me, leaderOnly: true, expectedUid: (long)req.PartyUid) is not { } myParty) return;

        lock (myParty.Sync)
        {
            myParty.FreeEnter = req.FreeEnterParty;
            myParty.Attribute.JoinableType = req.FreeEnterParty ? 1u : 0u;
            myParty.UpdatedAt = DateTime.UtcNow;
        }

        await party.Registry.RefreshAsync(myParty);
    }
}
