using Mistgate.Domain.Social;
using Mistgate.Game;
using Mistgate.Game.Guilds;
using Mistgate.Game.Social;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Social;

/// <summary>Leaving the world records the logout time that friend and guild lists show while the character is offline.</summary>
public sealed class LogoutTimeTests : IAsyncLifetime
{
    private const int FieldStage = 101003010;

    private TestServer _server = null!;

    public async Task InitializeAsync() => _server = await TestServer.StartAsync();

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [GameDataFact]
    public async Task Leaving_the_world_stores_the_logout_time_shown_in_friend_and_guild_lists()
    {
        var me = await _server.CreateCharacterAsync();
        var friend = _server.Connect(await _server.CreateCharacterAsync());
        await _server.WithDbAsync(async db =>
        {
            db.Set<Friendship>().Add(new Friendship { CharacterId = me, FriendId = friend.CharacterId });
            await db.SaveChangesAsync();
        });
        await friend.EnterWorldAsync(FieldStage, 0, 0);

        List<_friend_info> whileOnline = [];
        await _server.Connect(me).RunAsync<FriendService>(async (friends, _) => whileOnline = await friends.ListAsync(me));
        Assert.Equal(0ul, Assert.Single(whileOnline).FriendInfoBase.LastLogoutTime);

        var before = UnixTime.Now;
        var world = _server.Get<WorldService>();
        await world.LeaveAsync(world.Find(friend.CharacterId)!, reason: 0);

        var stored = (await _server.CharacterAsync(friend.CharacterId)).LastLogoutAt;
        Assert.NotNull(stored);
        Assert.InRange(UnixTime.Seconds(stored), before, UnixTime.Now);

        List<_friend_info> afterLogout = [];
        await _server.Connect(me).RunAsync<FriendService>(async (friends, _) => afterLogout = await friends.ListAsync(me));
        Assert.Equal((ulong)UnixTime.Seconds(stored), Assert.Single(afterLogout).FriendInfoBase.LastLogoutTime);

        long guildLogout = 0;
        await friend.RunAsync<GuildViewService>(async (views, _) =>
        {
            var character = await _server.CharacterAsync(friend.CharacterId);
            guildLogout = views.LogoutTime(character);
            await Task.CompletedTask;
        });
        Assert.Equal(UnixTime.Seconds(stored), guildLogout);
    }
}
