using Mistgate.Game.Fame;
using Mistgate.Game.Ranking;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Fame;

/// <summary>
/// CLIENT_GAME_FAME_LIST -> GAME_CLIENT_FAME_RANK (rank by power, score = the character's reputation) and one
/// GAME_CLIENT_FAME_DATA per FAME_CATEGORY with the scores of its fame quests (<see cref="FameService"/>).
/// </summary>
[Packet(PacketType.ClientGameFameList)]
public sealed class FameListHandler(FameService fame, RankingService ranking) : PacketHandler<CLIENT_GAME_FAME_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_FAME_LIST req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var categories = await fame.CategoriesAsync(characterId);

        var rank = await ranking.PowerRankAsync(characterId);
        await ctx.SendAsync(PacketType.GameClientFameRank, new GAME_CLIENT_FAME_RANK
        {
            Rank = (ulong)rank,
            Score = FameService.Total(categories),
            Level = FameService.StartLevel,
        });

        foreach (var category in categories)
        {
            var data = new GAME_CLIENT_FAME_DATA { FameData = category, Level = FameService.StartLevel };
            await ctx.SendAsync(PacketType.GameClientFameData, data);
        }
    }
}
