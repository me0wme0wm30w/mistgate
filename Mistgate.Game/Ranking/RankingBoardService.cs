using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Domain.Ranking;
using Mistgate.Game.Social;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Ranking;

/// <summary>
/// The ranking boards shown in the ranking window: the top characters of a power / level category (with guild plate,
/// profile and hall-of-hero likes) and the top clans by clan power.
/// </summary>
public sealed class RankingBoardService(GameDbContext db, RankingService ranking, SocialCardService cards)
{
    public const int BoardSize = 100;

    /// <summary>The board of a character category in one world.</summary>
    public async Task<GAME_CLIENT_CHARACTER_RANKING_INFO> CharacterBoardAsync(int worldId, RankingCategory category)
    {
        var board = new GAME_CLIENT_CHARACTER_RANKING_INFO();
        board.RankingInfo.AddRange(await ViewsAsync(await ranking.TopAsync(BoardSize, worldId, category)));

        return board;
    }

    /// <summary>The clan power board of one world.</summary>
    public async Task<GAME_CLIENT_GUILD_RANKING_INFO> ClanBoardAsync(int worldId)
    {
        var clans = (await ranking.ClanPowersAsync(worldId)).Take(BoardSize).ToList();
        var clanIds = clans.Select(clan => clan.Guild.Id).ToList();
        var masters = await cards.ForAsync(clans.Select(clan => clan.Guild.MasterId));
        var memberCounts = await db.Set<GuildMember>()
            .Where(member => clanIds.Contains(member.GuildId))
            .GroupBy(member => member.GuildId)
            .Select(group => new { GuildId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.GuildId, group => group.Count);

        var board = new GAME_CLIENT_GUILD_RANKING_INFO();
        board.GuildRankingInfo.AddRange(clans.Select((clan, index) => new _guild_ranking_info
        {
            Rank = index + 1,
            GuildUid = (ulong)clan.Guild.Id,
            GuildName = clan.Guild.Name,
            GuildMark = (uint)clan.Guild.Mark,
            GuildMarkEdge = (uint)clan.Guild.MarkEdge,
            MasterUid = (ulong)clan.Guild.MasterId,
            MasterNickname = clan.Guild.MasterName,
            MasterProfile = masters.GetValueOrDefault(clan.Guild.MasterId)?.Profile ?? "",
            GuildMemberNum = (uint)memberCounts.GetValueOrDefault(clan.Guild.Id),
            RankingValue = clan.Power,
        }));

        return board;
    }

    /// <summary>Wire rows of ranking entries, with guild plate, profile and like count.</summary>
    public async Task<List<_ranking_info>> ViewsAsync(IReadOnlyCollection<RankingEntry> entries)
    {
        var ids = entries.Select(entry => entry.CharacterId).ToList();
        var socialCards = await cards.ForAsync(ids);
        var likes = await db.Set<HallOfHeroVote>()
            .Where(vote => ids.Contains(vote.TargetId))
            .GroupBy(vote => vote.TargetId)
            .Select(group => new { TargetId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.TargetId, group => group.Count);

        return entries
            .Select(entry => new _ranking_info
            {
                Rank = entry.Rank,
                CharacterUid = (ulong)entry.CharacterId,
                Nickname = entry.Name,
                Class = entry.ClassId,
                Level = entry.Level,
                RankingValue = entry.Value,
                WorldUid = entry.WorldId,
                LikeCount = likes.GetValueOrDefault(entry.CharacterId),
                Profile = socialCards[entry.CharacterId].Profile,
                GuildInfo = socialCards[entry.CharacterId].Guild,
            })
            .ToList();
    }
}
