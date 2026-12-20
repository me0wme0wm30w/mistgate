using Mistgate.Game.Characters;
using Mistgate.Game.Guilds;
using Mistgate.Game.Ranking;
using Mistgate.Game.WorldServers;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Ranking;

/// <summary>
/// CLIENT_GAME_RANKING_INFO {rankingtype = RANKING_CATEGORY} -> the board of that category in the character's world
/// (GAME_CLIENT_CHARACTER_RANKING_INFO for power / level, overall or per class; GAME_CLIENT_GUILD_RANKING_INFO for clan
/// power), then GAME_CLIENT_RANKING_INFO with the character's rank and value in it. Categories whose score this server
/// does not keep get an empty board and no rank.
/// </summary>
[Packet(PacketType.ClientGameRankingInfo)]
public sealed class RankingInfoHandler(
    RankingService ranking,
    RankingBoardService boards,
    CharacterService characters,
    GuildService guilds,
    WorldRegistry worlds,
    GameTables data)
    : PacketHandler<CLIENT_GAME_RANKING_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_RANKING_INFO req)
    {
        var reply = new GAME_CLIENT_RANKING_INFO { Rankingtype = req.Rankingtype };
        var categoryId = (int)req.Rankingtype;

        if (ctx.Session.CharacterId is not { } characterId
            || await characters.FindAsync(characterId) is not { } character)
        {
            reply.Result = (uint)PacketError.CommonNotExistsCharacter;
        }
        else if (data.Table("RANKING_CATEGORY").Find("CategoryId", categoryId) is null)
        {
            reply.Result = (uint)PacketError.RankingInvalidRankingType;
        }
        else
        {
            var category = RankingCategory.From(categoryId);
            await SendBoardAsync(ctx, category);

            var value = await ValueAsync(character, category);
            reply.Myrank = (uint)await ranking.RankAsync(characterId, categoryId);
            reply.CurrentRankingValue = value;
            reply.CurrentValue = value;
        }

        await ctx.SendAsync(PacketType.GameClientRankingInfo, reply);
    }

    private async Task SendBoardAsync(PacketContext ctx, RankingCategory category)
    {
        var worldId = worlds.WorldOf(ctx.Session);

        if (category.Metric == RankingMetric.ClanPower)
        {
            await ctx.SendAsync(PacketType.GameClientGuildRankingInfo, await boards.ClanBoardAsync(worldId));
            return;
        }

        var board = category.IsCharacterRanking
            ? await boards.CharacterBoardAsync(worldId, category)
            : new GAME_CLIENT_CHARACTER_RANKING_INFO();
        await ctx.SendAsync(PacketType.GameClientCharacterRankingInfo, board);
    }

    /// <summary>The character's own score in the category (its clan's total for clan power).</summary>
    private async Task<uint> ValueAsync(Domain.Characters.Character character, RankingCategory category)
    {
        var value = category.Metric switch
        {
            RankingMetric.Power => character.CombatPoint,
            RankingMetric.Level => character.Level,
            RankingMetric.ClanPower when await guilds.MineAsync(character.Id) is { } mine =>
                await guilds.TotalCombatPointAsync(mine.Guild.Id),
            _ => 0,
        };

        return (uint)Math.Clamp(value, 0, uint.MaxValue);
    }
}
