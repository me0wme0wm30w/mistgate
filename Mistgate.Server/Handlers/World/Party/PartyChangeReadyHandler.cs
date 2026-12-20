using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Party;

/// <summary>CLIENT_WORLD_PARTY_CHANGE_READY -> WORLD_CLIENT_PARTY_NOTIFY_CHANGE_READY to every member.</summary>
[Packet(PacketType.ClientWorldPartyChangeReady)]
public sealed class PartyChangeReadyHandler(PartyService party, PresenceService presence)
    : PacketHandler<CLIENT_WORLD_PARTY_CHANGE_READY>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_PARTY_CHANGE_READY req)
    {
        if (presence.Me(ctx) is not { } me) return;
        if (await party.MineAsync(me, expectedUid: (long)req.PartyUid) is not { } myParty) return;
        if (myParty.Member(me.CharacterId) is not { } member) return;

        if (member.IsReady == req.IsReady)
        {
            await party.ErrorAsync(me, PacketError.PartyChangeReadySameValue);
            return;
        }

        lock (myParty.Sync)
        {
            member.IsReady = req.IsReady;
        }

        await party.Registry.BroadcastAsync(
            myParty,
            PacketType.WorldClientPartyNotifyChangeReady,
            _ => new WORLD_CLIENT_PARTY_NOTIFY_CHANGE_READY
            {
                ChangeUserUid = (ulong)me.CharacterId,
                IsReady = req.IsReady,
            });
    }
}
