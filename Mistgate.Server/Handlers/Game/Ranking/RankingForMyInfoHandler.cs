using Mistgate.Game.Ranking;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Ranking;

/// <summary>
/// CLIENT_GAME_RANKING_FOR_MY_INFO -> GAME_CLIENT_RANKING_FOR_MY_INFO: the character's level and power ranks.
/// </summary>
[Packet(PacketType.ClientGameRankingForMyInfo)]
public sealed class RankingForMyInfoHandler(RankingService ranking) : PacketHandler<CLIENT_GAME_RANKING_FOR_MY_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_RANKING_FOR_MY_INFO req)
    {
        var reply = new GAME_CLIENT_RANKING_FOR_MY_INFO();

        if (ctx.Session.CharacterId is not { } characterId)
        {
            reply.Result = (uint)PacketError.CommonNotExistsCharacter;
        }
        else
        {
            reply.Level = (uint)await ranking.LevelRankAsync(characterId);
            reply.CombatPoint = (uint)await ranking.PowerRankAsync(characterId);
        }

        await ctx.SendAsync(PacketType.GameClientRankingForMyInfo, reply);
    }
}
