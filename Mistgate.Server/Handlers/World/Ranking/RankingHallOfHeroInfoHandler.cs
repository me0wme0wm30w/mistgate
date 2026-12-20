using Mistgate.Game.Ranking;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Ranking;

/// <summary>
/// CLIENT_WORLD_RANKING_HALL_OF_HERO_INFO -> WORLD_CLIENT_RANKING_HALL_OF_HERO_INFO: top 3 heroes, top 100 and whether
/// I voted today.
/// </summary>
[Packet(PacketType.ClientWorldRankingHallOfHeroInfo)]
public sealed class RankingHallOfHeroInfoHandler(RankingService ranking, RankingBoardService boards, WorldRegistry worlds)
    : PacketHandler<CLIENT_WORLD_RANKING_HALL_OF_HERO_INFO>
{
    private const int TopListSize = 100;
    private const int HeroCount = 3;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_RANKING_HALL_OF_HERO_INFO req)
    {
        var reply = new WORLD_CLIENT_RANKING_HALL_OF_HERO_INFO();

        if (ctx.Session.CharacterId is { } characterId)
        {
            reply.MyVoteState = await ranking.VotedTodayAsync(characterId) ? 1 : 0;
        }

        // Heroes are ranked within the session's own world.
        var top = await boards.ViewsAsync(await ranking.TopAsync(TopListSize, worlds.WorldOf(ctx.Session)));
        reply.RankingInfo.AddRange(top.Where(view => view.Rank <= HeroCount));
        reply.RankingTop100Info.AddRange(top);

        await ctx.SendAsync(PacketType.WorldClientRankingHallOfHeroInfo, reply);
    }
}
