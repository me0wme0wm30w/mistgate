using Mistgate.Game.Party;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Party;

/// <summary>CLIENT_WORLD_PARTY_SEARCH -> WORLD_CLIENT_PARTY_SEARCH with the party's info when it exists.</summary>
[Packet(PacketType.ClientWorldPartySearch)]
public sealed class PartySearchHandler(PartyRegistry parties, WorldService world)
    : PacketHandler<CLIENT_WORLD_PARTY_SEARCH>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_PARTY_SEARCH req)
    {
        var target = parties.Get((long)req.TargetPartyUid);

        var reply = new WORLD_CLIENT_PARTY_SEARCH
        {
            TargetPartyUid = req.TargetPartyUid,
            IsExist = target is not null,
            IsDungeonParty = req.IsDungeonParty,
        };

        if (target is not null)
        {
            reply.TotalPartyInfo = PartyViews.Total(target, world);
        }

        await ctx.SendAsync(PacketType.WorldClientPartySearch, reply);
    }
}
