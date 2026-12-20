using Mistgate.Game.Party;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Domination;

/// <summary>
/// CLIENT_SERVER_FIND_DUNGEON_PARTY_LIST -> SERVER_CLIENT_FIND_DUNGEON_PARTY_LIST_START / _LIST (chunks of 20) / _END:
/// open parties of every world for a dungeon stage type / target stage / stage group (world_id 0 = all worlds).
/// </summary>
[Packet(PacketType.ClientServerFindDungeonPartyList)]
public sealed class FindDungeonPartyListHandler(BattleTeamService teams, WorldService world)
    : PacketHandler<CLIENT_SERVER_FIND_DUNGEON_PARTY_LIST>
{
    private const int PartiesPerPacket = 20;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_SERVER_FIND_DUNGEON_PARTY_LIST req)
    {
        var start = new SERVER_CLIENT_FIND_DUNGEON_PARTY_LIST_START
        {
            PartyStageType = req.PartyStageType,
            IsGuildParty = req.IsGuildParty,
            TargetStageIdx = req.TargetStageIdx,
        };
        await ctx.SendAsync(PacketType.ServerClientFindDungeonPartyListStart, start);

        var parties = teams.FindAcrossWorlds(req, ctx.Session.CharacterId ?? 0);
        foreach (var chunk in parties.Chunk(PartiesPerPacket))
        {
            var list = new SERVER_CLIENT_FIND_DUNGEON_PARTY_LIST();
            list.FindPartyList.AddRange(chunk.Select(party => PartyViews.Total(party, world)));

            await ctx.SendAsync(PacketType.ServerClientFindDungeonPartyList, list);
        }

        var end = new SERVER_CLIENT_FIND_DUNGEON_PARTY_LIST_END
        {
            PartyStageType = req.PartyStageType,
            IsGuildParty = req.IsGuildParty,
            TargetStageIdx = req.TargetStageIdx,
        };
        await ctx.SendAsync(PacketType.ServerClientFindDungeonPartyListEnd, end);
    }
}
