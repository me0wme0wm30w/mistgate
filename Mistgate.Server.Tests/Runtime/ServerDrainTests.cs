using Microsoft.EntityFrameworkCore;
using Mistgate.Config;
using Mistgate.Game.Instances;
using Mistgate.Game.Runtime;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Front;
using Mistgate.Server.Handlers.Gateway;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Runtime;

/// <summary>
/// The graceful stop: once draining, logins and new dungeon entries are refused and everyone online is told; at the end
/// everyone still online is saved and disconnected.
/// </summary>
public sealed class ServerDrainTests : IAsyncLifetime
{
    private const int FieldStage = 101003010;

    private TestServer _server = null!;

    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync());
        await _client.EnterWorldAsync(FieldStage, 0, 0);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private ServerDrainRegistry Drain => _server.Get<ServerDrainRegistry>();

    [GameDataFact]
    public async Task Logins_are_accepted_until_the_drain_begins()
    {
        var playerKey = await _server.WithDbAsync(db => db.Accounts.Select(account => account.PlayerKey).FirstAsync());
        var newcomer = _server.Connect(0);
        await newcomer.SendAsync<ServiceAuthHandler>(new CLIENT_FRONT_SERVICE_AUTH { PlayerKey = playerKey });

        var reply = Assert.Single(newcomer.Received<FRONT_CLIENT_SERVICE_AUTH_V3>(PacketType.FrontClientServiceAuthV3));
        Assert.Equal(0, reply.Result);
    }

    [GameDataFact]
    public async Task A_draining_server_refuses_new_logins()
    {
        Assert.True(await Drain.BeginAsync());

        var newcomer = _server.Connect(0);
        await newcomer.SendAsync<AuthLoginTestHandler>(new CLIENT_FRONT_AUTH_LOGIN_TEST { Email = "late" });
        await newcomer.SendAsync<ServiceAuthHandler>(new CLIENT_FRONT_SERVICE_AUTH { PlayerKey = "late-key" });
        await newcomer.SendAsync<GameAuthHandler>(new _packet_c_auth { AccountUid = 1 });

        var login = Assert.Single(newcomer.Received<FRONT_CLIENT_AUTH_LOGIN_V3>(PacketType.FrontClientAuthLoginV3));
        Assert.Equal((int)PacketError.AuthErrorServerChecking, login.Result);
        Assert.Empty(login.WorldList);

        var service = Assert.Single(newcomer.Received<FRONT_CLIENT_SERVICE_AUTH_V3>(PacketType.FrontClientServiceAuthV3));
        Assert.Equal((int)PacketError.AuthErrorServerChecking, service.Result);

        var auth = Assert.Single(newcomer.Received<_packet_s_auth>(PacketType.GameClientAuth));
        Assert.Equal((int)PacketError.AuthErrorServerChecking, auth.Result);
    }

    [GameDataFact]
    public async Task A_draining_server_refuses_new_dungeon_entries()
    {
        await Drain.BeginAsync();

        var dungeonId = TestServer.Data.Table("INSTANCE_DUNGEON_INFO").Rows.First().Int("DungeonId");
        var result = -1;
        await _client.RunAsync<InstanceService>(async (instances, ctx) =>
            result = await instances.EnterAsync(ctx, dungeonId, withParty: false));

        Assert.Equal((int)PacketError.CommonCanNotUseContents, result);
        Assert.Empty(_server.Get<InstanceRegistry>().All);
    }

    [GameDataFact]
    public async Task Everyone_online_is_told_once()
    {
        Assert.True(await Drain.BeginAsync());
        Assert.False(await Drain.BeginAsync());

        var notice = Assert.Single(_client.Received<CHATTING_CLIENT_NOTIFY_NOTICE>(PacketType.ChattingClientNotifyNotice));
        Assert.Equal(_server.Get<ServerConfig>().RuntimeState.DrainNotice, notice.Message);
    }

    [GameDataFact]
    public async Task Players_still_online_after_the_grace_period_are_saved_and_disconnected()
    {
        await Drain.BeginAsync();

        Assert.False(await Drain.WaitForPlayersAsync(TimeSpan.Zero, CancellationToken.None));
        Assert.Equal(1, await Drain.DisconnectAllAsync());

        Assert.Empty(_server.Get<WorldService>().Online);
        Assert.True(_client.Session.CloseRequested);
        Assert.True(await Drain.WaitForPlayersAsync(TimeSpan.Zero, CancellationToken.None));
    }
}
