using Mistgate.Game.Ranking;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Ranking;

/// <summary>
/// CLIENT_WORLD_RANKING_HALL_OF_HERO_LIKE_VOTE: one like per day for a hero. No reply id; the next HALL_OF_HERO_INFO
/// shows it.
/// </summary>
[Packet(PacketType.ClientWorldRankingHallOfHeroLikeVote)]
public sealed class RankingHallOfHeroLikeVoteHandler(RankingService ranking)
    : PacketHandler<CLIENT_WORLD_RANKING_HALL_OF_HERO_LIKE_VOTE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_RANKING_HALL_OF_HERO_LIKE_VOTE req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var error = await ranking.VoteAsync(characterId, (long)req.LikeCharacterUid);
        if (error != 0)
        {
            ctx.Log.LogInformation(
                "hall of hero vote by {Id} for {Target} refused ({Error})",
                characterId,
                req.LikeCharacterUid,
                error);
        }
    }
}
