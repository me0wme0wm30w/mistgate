using Mistgate.Game.DeadValley;
using Mistgate.Game.Instances;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.DeadValley;

/// <summary>
/// CLIENT_GAME_DEADVALLEY_INFO -> GAME_CLIENT_DEADVALLEY_INFO: tickets, current season, own score/rank, promotion
/// score.
/// </summary>
[Packet(PacketType.ClientGameDeadvalleyInfo)]
public sealed class DeadvalleyInfoHandler(DungeonService dungeons, DeadValleyService valley)
    : PacketHandler<CLIENT_GAME_DEADVALLEY_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DEADVALLEY_INFO req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (season, start, end) = valley.Season();
        var (score, rank) = await valley.ScoreAsync(characterId, season);

        var reply = new GAME_CLIENT_DEADVALLEY_INFO
        {
            MyScore = (int)score,
            MyRank = rank,
            NeedPromotionScore = valley.PromotionScore,
        };
        reply.DungeonTicketInfoList.AddRange(await dungeons.AllTicketsAsync(characterId));
        reply.SeasonInfo.Add(new _dead_valley_season_info { SeasonId = season, StartTime = start, EndTime = end });

        await ctx.SendAsync(PacketType.GameClientDeadvalleyInfo, reply);
    }
}
