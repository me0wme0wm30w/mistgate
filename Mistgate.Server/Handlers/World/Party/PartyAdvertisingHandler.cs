using Mistgate.Game.Characters;
using Mistgate.Game.Chatting;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Party;

/// <summary>
/// CLIENT_WORLD_PARTY_ADVERTISING -> leader lists the party in the finder and posts a party link (share_type party) on
/// the world channel.
/// </summary>
[Packet(PacketType.ClientWorldPartyAdvertising)]
public sealed class PartyAdvertisingHandler(PartyService party, PresenceService presence, ChatService chat)
    : PacketHandler<CLIENT_WORLD_PARTY_ADVERTISING>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_PARTY_ADVERTISING req)
    {
        if (presence.Me(ctx) is not { } me) return;
        if (await party.MineAsync(me, leaderOnly: true) is not { } myParty) return;

        lock (myParty.Sync)
        {
            myParty.Advertised = true;
            myParty.UpdatedAt = DateTime.UtcNow;
        }

        await chat.BroadcastAsync(me, ChatChannel.World, myParty.Uid.ToString(), shareType: ChatShareType.Party);
    }
}
