using Mistgate.Game.Party;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Party;

/// <summary>
/// CLIENT_WORLD_GET_PARTY_INFO -> GAME_CLIENT_PARTY_INFO for the requested (or the caller's own) party. Another party is
/// shown only when it is publicly listed (not hidden, no password); otherwise the reply is empty, as for an unknown party.
/// </summary>
[Packet(PacketType.ClientWorldGetPartyInfo)]
public sealed class GetPartyInfoHandler(PartyRegistry parties, WorldService world) : PacketHandler<_packet_s_party_info>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_s_party_info req)
    {
        var characterId = ctx.Session.CharacterId ?? 0;
        var own = parties.Of(characterId);
        var requested = req.PartyUid == 0 ? own : parties.Get((long)req.PartyUid);

        // another party's details only when it is publicly listed
        if (requested is not null && requested != own && !requested.IsPublic)
        {
            requested = null;
        }

        var reply = new _packet_s_party_info
        {
            ReceiveUserUid = (ulong)characterId,
            PartyUid = (ulong)(requested?.Uid ?? 0),
        };

        if (requested is not null)
        {
            reply.TotalPartyInfo = PartyViews.Total(requested, world);
        }

        await ctx.SendAsync(PacketType.GameClientPartyInfo, reply);
    }
}
