using Mistgate.Domain.Characters;
using Mistgate.Domain.Guilds;
using Mistgate.Domain.Social;
using Mistgate.Game.Social;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.World.Search;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Social;

/// <summary>
/// Social lists show real guild and profile data: friend entries, friend recommendations and the character / guild
/// search.
/// </summary>
public sealed class SocialListTests : IAsyncLifetime
{
    private const int FieldStage = 101003010;
    private const int GuildSearch = 2;
    private const int CharacterSearch = 1;

    private TestServer _server = null!;

    public async Task InitializeAsync() => _server = await TestServer.StartAsync();

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private Task<Guild> AddGuildAsync(string name, int level, params long[] memberIds)
    {
        return _server.WithDbAsync(async db =>
        {
            var guild = new Guild { Name = name, Level = level, Mark = 7, MasterName = "Boss" };
            db.Set<Guild>().Add(guild);
            await db.SaveChangesAsync();

            db.Set<GuildMember>().AddRange(memberIds.Select(id => new GuildMember { CharacterId = id, GuildId = guild.Id }));
            await db.SaveChangesAsync();

            return guild;
        });
    }

    private Task AddAsync<T>(T row) where T : class
    {
        return _server.WithDbAsync(async db =>
        {
            db.Set<T>().Add(row);
            await db.SaveChangesAsync();
        });
    }

    [GameDataFact]
    public async Task A_friend_entry_carries_the_friends_guild_plate_profile_and_shown_title()
    {
        var me = await _server.CreateCharacterAsync();
        var friend = await _server.CreateCharacterAsync();
        var guild = await AddGuildAsync("Wolves", 1, friend);
        await AddAsync(new Friendship { CharacterId = me, FriendId = friend });
        await AddAsync(new CharacterProfile
        {
            CharacterId = friend,
            Profile = "hello",
            CustomTitle = "Hunter",
            CustomTitleShow = true,
        });

        List<_friend_info> list = [];
        await _server.Connect(me).RunAsync<FriendService>(async (friends, _) => list = await friends.ListAsync(me));

        var entry = Assert.Single(list).FriendInfoBase;
        Assert.Equal(((ulong)guild.Id, "Wolves", 7u), (entry.GuildUid, entry.GuildName, entry.GuildMark));
        Assert.Equal(("hello", "Hunter"), (entry.Profile, entry.CustomTitle));
    }

    [GameDataFact]
    public async Task Recommendations_leave_out_blocked_and_already_invited_players()
    {
        var me = _server.Connect(await _server.CreateCharacterAsync());
        var blocked = _server.Connect(await _server.CreateCharacterAsync());
        var invited = _server.Connect(await _server.CreateCharacterAsync());
        var stranger = _server.Connect(await _server.CreateCharacterAsync());
        foreach (var client in new[] { me, blocked, invited, stranger })
        {
            await client.EnterWorldAsync(FieldStage, 0, 0);
        }

        await AddAsync(new ChatBlock { CharacterId = me.CharacterId, BlockedId = blocked.CharacterId });
        await AddAsync(new FriendRequest { SenderId = me.CharacterId, ReceiverId = invited.CharacterId });

        List<_recommend_friend_info> recommended = [];
        await me.RunAsync<FriendService>(async (friends, _) => recommended = await friends.RecommendAsync(me.CharacterId));

        var uids = recommended.Select(entry => entry.FriendInfoBase.FriendUid).ToList();
        Assert.Contains((ulong)stranger.CharacterId, uids);
        Assert.DoesNotContain((ulong)blocked.CharacterId, uids);
        Assert.DoesNotContain((ulong)invited.CharacterId, uids);
        Assert.DoesNotContain((ulong)me.CharacterId, uids);
    }

    [GameDataFact]
    public async Task Guild_search_finds_guilds_by_part_of_their_name_with_their_ranking_position()
    {
        var client = _server.Connect(await _server.CreateCharacterAsync());
        await AddGuildAsync("IronWolf", 5);
        await AddGuildAsync("SilverWolf", 3);
        await AddGuildAsync("Ravens", 9);

        await client.SendAsync<SearchHandler>(new CLIENT_WORLD_SEARCH
        {
            SearchType = GuildSearch,
            SearchString = "wolf",
            RequestPage = 1,
        });

        var reply = Assert.Single(client.Received<WORLD_CLIENT_SEARCH_GUILD>(PacketType.WorldClientSearchGuild));
        var found = reply.SearchInfo.Select(info => (info.GuildName, info.Rank, info.MasterName)).ToList();
        Assert.Equal([("IronWolf", 2, "Boss"), ("SilverWolf", 3, "Boss")], found);
    }

    [GameDataFact]
    public async Task Character_search_shows_the_guild_plate_and_profile()
    {
        var client = _server.Connect(await _server.CreateCharacterAsync());
        var target = await _server.CreateCharacterAsync();
        await AddGuildAsync("Wolves", 1, target);
        await AddAsync(new CharacterProfile { CharacterId = target, Profile = "hello" });
        var name = (await _server.CharacterAsync(target)).Name;

        await client.SendAsync<SearchHandler>(new CLIENT_WORLD_SEARCH
        {
            SearchType = CharacterSearch,
            SearchString = name,
            RequestPage = 1,
        });

        var reply = Assert.Single(client.Received<WORLD_CLIENT_SEARCH_CHARACTER>(PacketType.WorldClientSearchCharacter));
        var info = Assert.Single(reply.SearchInfo, entry => entry.CharacterUid == target);
        Assert.Equal(("Wolves", "hello"), (info.GuildInfo.GuildName, info.Profile));
    }
}
