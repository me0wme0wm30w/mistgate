using Mistgate.Game.Party;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Party;

/// <summary>
/// CLIENT_GAME_REQ_FIND_INFINITE_DUNGEON_PARTY_LIST -> ACK_FIND_INFINITE_DUNGEON_PARTY_LIST_START / _LIST / _END with
/// matching open parties.
/// </summary>
[Packet(PacketType.ClientGameReqFindInfiniteDungeonPartyList)]
public sealed class ReqFindInfiniteDungeonPartyListHandler(PartyService party, WorldService world)
    : PacketHandler<CLIENT_GAME_REQ_FIND_INFINITE_DUNGEON_PARTY_LIST>
{
    private const int PartiesPerPage = 20;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQ_FIND_INFINITE_DUNGEON_PARTY_LIST req)
    {
        var start = new SERVER_CLIENT_ACK_FIND_INFINITE_DUNGEON_PARTY_LIST_START
        {
            FindDungeonGroup = req.FindDungeonGroup,
            FindStageTid = req.FindStageTid,
        };
        await ctx.SendAsync(PacketType.ServerClientAckFindInfiniteDungeonPartyListStart, start);

        var found = party.Find(0, 0, 0, ctx.Session.CharacterId ?? 0)
            .Where(candidate => Matches(candidate, req))
            .ToList();

        foreach (var chunk in found.Chunk(PartiesPerPage))
        {
            var page = new SERVER_CLIENT_ACK_FIND_INFINITE_DUNGEON_PARTY_LIST
            {
                FindDungeonGroup = req.FindDungeonGroup,
                FindStageTid = req.FindStageTid,
            };
            page.FindPartyList.AddRange(chunk.Select(match => PartyViews.Total(match, world)));
            await ctx.SendAsync(PacketType.ServerClientAckFindInfiniteDungeonPartyList, page);
        }

        var end = new SERVER_CLIENT_ACK_FIND_INFINITE_DUNGEON_PARTY_LIST_END
        {
            FindDungeonGroup = req.FindDungeonGroup,
            FindStageTid = req.FindStageTid,
        };
        await ctx.SendAsync(PacketType.ServerClientAckFindInfiniteDungeonPartyListEnd, end);
    }

    private static bool Matches(PartyGroup candidate, CLIENT_GAME_REQ_FIND_INFINITE_DUNGEON_PARTY_LIST req)
    {
        var stageMatches = req.FindStageTid == 0 || candidate.Attribute.PartyTargetStageIndex == req.FindStageTid;
        var groupMatches = req.FindDungeonGroup == 0 || candidate.Attribute.StageGroup == (int)req.FindDungeonGroup;

        return stageMatches && groupMatches;
    }
}
