using Mistgate.Domain.Characters;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Characters;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Social;

/// <summary>
/// What players see of each other in the field: the guild name plate and titles in the appear, and the field broadcasts
/// that update players already watching (FieldIdentityService).
/// </summary>
public sealed class FieldIdentityTests : IAsyncLifetime
{
    private const int FieldStage = 101003010;
    private const int TitleId = 1001;
    private const int TitleBg = 2;

    private TestServer _server = null!;

    public async Task InitializeAsync() => _server = await TestServer.StartAsync();

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private PlayerEntity Live(TestClient client) => _server.Get<WorldService>().Find(client.CharacterId)!;

    private async Task<(TestClient Watched, TestClient Watcher)> TwoPlayersSideBySideAsync()
    {
        var watched = _server.Connect(await _server.CreateCharacterAsync());
        var watcher = _server.Connect(await _server.CreateCharacterAsync());
        await watched.EnterWorldAsync(FieldStage, 0, 0);
        await watcher.EnterWorldAsync(FieldStage, 100, 0);
        watched.ClearSent();
        watcher.ClearSent();

        return (watched, watcher);
    }

    private Task<Guild> AddGuildAsync(long memberId, string name)
    {
        return _server.WithDbAsync(async db =>
        {
            var guild = new Guild { Name = name, Mark = 3, MarkEdge = 4, MasterId = memberId };
            db.Set<Guild>().Add(guild);
            await db.SaveChangesAsync();

            db.Set<GuildMember>().Add(new GuildMember { CharacterId = memberId, GuildId = guild.Id });
            await db.SaveChangesAsync();

            return guild;
        });
    }

    [GameDataFact]
    public async Task Entering_the_field_shows_the_guild_plate_and_the_shown_titles_in_the_appear()
    {
        var client = _server.Connect(await _server.CreateCharacterAsync());
        await AddGuildAsync(client.CharacterId, "Wolves");
        await client.RunAsync<ProfileService>(async (profiles, _) =>
        {
            var profile = await profiles.GetAsync(client.CharacterId);
            (profile.CustomTitle, profile.CustomTitleShow) = ("Hunter", true);
            (profile.EndlessTitleId, profile.EndlessTitleBg) = (TitleId, TitleBg);
            await profiles.SaveAsync();
        });
        await client.EnterWorldAsync(FieldStage, 0, 0);

        await client.RunAsync<FieldIdentityService>((identity, _) => identity.LoadAsync(Live(client)));

        var appear = Live(client).ToAppear();
        Assert.Equal(("Wolves", 3u, 4u), (appear.GuildInfo.GuildName, appear.GuildInfo.GuildMark, appear.GuildInfo.GuildMarkEdge));
        Assert.Equal(("Hunter", TitleId, TitleBg), (appear.CustomTitle, appear.EndlessTitleId, appear.EndlessTitleBg));
    }

    [GameDataFact]
    public async Task A_hidden_custom_title_is_not_in_the_appear()
    {
        var client = _server.Connect(await _server.CreateCharacterAsync());
        await client.EnterWorldAsync(FieldStage, 0, 0);

        Live(client).CustomTitle = "Old";
        await client.RunAsync<FieldIdentityService>((identity, _) =>
        {
            identity.CustomTitleChanged(new CharacterProfile { CharacterId = client.CharacterId, CustomTitle = "Hunter" });
            return Task.CompletedTask;
        });

        Assert.Equal("", Live(client).ToAppear().CustomTitle);
    }

    [GameDataFact]
    public async Task Joining_and_leaving_a_guild_updates_the_plate_and_tells_the_players_around()
    {
        var (watched, watcher) = await TwoPlayersSideBySideAsync();
        var guild = await AddGuildAsync(watched.CharacterId, "Wolves");

        await watched.RunAsync<FieldIdentityService>((identity, _) => identity.GuildJoinedAsync(watched.CharacterId, guild));

        Assert.Equal("Wolves", Live(watched).ToAppear().GuildInfo.GuildName);
        var joined = Assert.Single(
            watcher.Received<GAME_CLIENT_GUILD_JOIN_FIELD_BROADCAST>(PacketType.GameClientGuildJoinFieldBroadcast));
        Assert.Equal((ulong)watched.CharacterId, joined.Uid);

        await watched.RunAsync<FieldIdentityService>((identity, _) => identity.GuildLeftAsync(watched.CharacterId));

        Assert.Null(Live(watched).ToAppear().GuildInfo);
        Assert.Single(watcher.Received<GAME_CLIENT_GUILD_MEMBER_LEAVE_FIELD_BROADCAST>(
            PacketType.GameClientGuildMemberLeaveFieldBroadcast));
    }

    [GameDataFact]
    public async Task A_new_endless_title_is_broadcast_to_the_players_around_and_kept_for_later_appears()
    {
        var (watched, watcher) = await TwoPlayersSideBySideAsync();

        await watched.RunAsync<FieldIdentityService>((identity, _) =>
            identity.EndlessTitleChangedAsync(watched.CharacterId, TitleId, TitleBg));

        var broadcast = Assert.Single(watcher.Received<GAME_CLIENT_ENDLESS_TITLE_CHANGE_FIELD_BROADCAST>(
            PacketType.GameClientEndlessTitleChangeFieldBroadcast));
        Assert.Equal(((ulong)watched.CharacterId, TitleId, TitleBg), (broadcast.UserUid, broadcast.TitleId, broadcast.TitleBg));
        Assert.Equal(TitleId, Live(watched).ToAppear().EndlessTitleId);
        Assert.Empty(watched.Received<GAME_CLIENT_ENDLESS_TITLE_CHANGE_FIELD_BROADCAST>(
            PacketType.GameClientEndlessTitleChangeFieldBroadcast));
    }
}
