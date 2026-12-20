using Mistgate.Domain.Characters;
using Mistgate.Game.Characters;
using Mistgate.Game.Guilds;
using Mistgate.Game.Social;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Search;

/// <summary>
/// CLIENT_WORLD_SEARCH -> WORLD_CLIENT_SEARCH_CHARACTER (10 per page, with guild plate and profile) for character
/// searches, WORLD_CLIENT_SEARCH_GUILD (guilds whose name contains the text, with their ranking position) for guild
/// searches.
/// </summary>
[Packet(PacketType.ClientWorldSearch)]
public sealed class SearchHandler(PresenceService presence, SocialCardService cards, GuildMemberService guildMembers)
    : PacketHandler<CLIENT_WORLD_SEARCH>
{
    private const int GuildSearch = 2;
    private const int PageSize = 10;
    private const int MaxResults = 100;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_SEARCH req)
    {
        if (req.SearchType == GuildSearch)
        {
            var guilds = new WORLD_CLIENT_SEARCH_GUILD
            {
                RequestPage = req.RequestPage,
                SearchString = req.SearchString,
                WorldId = req.WorldId,
                UiType = req.UiType,
            };
            guilds.SearchInfo.AddRange(await guildMembers.SearchByNameAsync(req.WorldId, req.SearchString, req.RequestPage));
            await ctx.SendAsync(PacketType.WorldClientSearchGuild, guilds);
            return;
        }

        var page = Math.Max(1, req.RequestPage);
        var found = await presence.SearchAsync(req.SearchString, max: MaxResults);
        if (req.WorldId != 0)
        {
            found = found.Where(character => character.WorldId == req.WorldId).ToList();
        }

        var reply = new WORLD_CLIENT_SEARCH_CHARACTER
        {
            RequestPage = page,
            SearchString = req.SearchString,
            UiType = req.UiType,
            WorldId = req.WorldId,
        };

        var firstRank = (page - 1) * PageSize;
        var shown = found.Skip(firstRank).Take(PageSize).ToList();
        var online = await presence.LocateManyAsync(shown.Select(character => character.Id));
        var socialCards = await cards.ForAsync(shown.Select(character => character.Id));

        var rank = firstRank;
        foreach (var character in shown)
        {
            rank++;
            reply.SearchInfo.Add(ToSearchInfo(character, rank, online.ContainsKey(character.Id), socialCards[character.Id]));
        }

        await ctx.SendAsync(PacketType.WorldClientSearchCharacter, reply);
    }

    private static _character_search_info ToSearchInfo(Character character, int rank, bool isOnline, SocialCard card)
    {
        return new _character_search_info
        {
            GuildInfo = card.Guild,
            Rank = rank,
            CharacterUid = character.Id,
            Nickname = character.Name,
            Level = character.Level,
            Profile = card.Profile,
            CombatPoint = character.CombatPoint,
            CharClass = character.ClassId,
            IsOnline = isOnline,
            IsGuildInvite = false,
        };
    }
}
