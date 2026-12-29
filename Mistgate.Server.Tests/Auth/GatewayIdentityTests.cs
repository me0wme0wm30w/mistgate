using Google.Protobuf;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Mistgate.Game.World;
using Mistgate.Game.WorldServers;
using Mistgate.Net;
using Mistgate.Net.Handling;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Enter;
using Mistgate.Server.Handlers.Gateway;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Auth;

/// <summary>
/// A Gateway connection acts for an account only after it authenticated: before that, only the authentication,
/// reconnect and keep-alive packets are handled, and a character id from the client never enters the world or selects
/// a character of another account.
/// </summary>
public sealed class GatewayIdentityTests : IAsyncLifetime
{
    private static readonly HandlerCatalog Catalog = new(typeof(GameAuthHandler).Assembly);

    private TestServer _server = null!;

    private long _victimId;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _victimId = await _server.CreateCharacterAsync();
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [GameDataFact]
    public async Task Before_authentication_only_auth_and_keep_alive_packets_are_handled()
    {
        var client = Anonymous();
        var router = GatewayRouter();

        await DispatchAsync(router, client, PacketType.ClientGameNotifyWarpReady,
            new _packet_c_warpZone { Uid = (ulong)_victimId });
        await DispatchAsync(router, client, PacketType.ClientGatewayHeartbeat, new CLIENT_GATEWAY_HEARTBEAT());

        Assert.Empty(client.Received<GAME_CLIENT_WARP_START>(PacketType.GameClientWarpStart));
        Assert.Null(client.Session.CharacterId);
        Assert.NotEmpty(client.Sent);
    }

    [GameDataFact]
    public async Task Warp_ready_needs_an_authenticated_owner()
    {
        var anonymous = Anonymous();
        await anonymous.SendAsync<NotifyWarpReadyHandler>(new _packet_c_warpZone { Uid = (ulong)_victimId });

        var stranger = await SignedInStrangerAsync();
        await stranger.SendAsync<NotifyWarpReadyHandler>(new _packet_c_warpZone { Uid = (ulong)_victimId });

        Assert.Empty(anonymous.Received<GAME_CLIENT_WARP_START>(PacketType.GameClientWarpStart));
        Assert.Empty(stranger.Received<GAME_CLIENT_WARP_START>(PacketType.GameClientWarpStart));
        Assert.Null(_server.Get<WorldService>().Find(_victimId));
    }

    [GameDataFact]
    public async Task Game_login_never_binds_another_account()
    {
        var anonymous = Anonymous();
        await anonymous.SendAsync<GameLoginHandler>(new _packet_c_login { Uid = (ulong)_victimId });

        Assert.Null(anonymous.Session.AccountId);
        Assert.NotEqual(_victimId, anonymous.Session.CharacterId);
        Assert.NotEqual(0, Assert.Single(anonymous.Received<_packet_s_login>(PacketType.GameClientLogin)).Result);
    }

    [GameDataFact]
    public async Task Trans_server_select_needs_an_authenticated_owner()
    {
        var anonymous = Anonymous();
        await anonymous.RunAsync<ServerTravelService>((travel, ctx) => travel.SelectAsync(ctx, _victimId, isReturn: true));

        var stranger = await SignedInStrangerAsync();
        await stranger.RunAsync<ServerTravelService>((travel, ctx) => travel.SelectAsync(ctx, _victimId, isReturn: false));

        Assert.Null(anonymous.Session.AccountId);
        Assert.Empty(anonymous.Received<WORLD_CLIENT_SELECT_CHARACTER>(PacketType.WorldClientSelectCharacter));
        Assert.Empty(stranger.Received<WORLD_CLIENT_SELECT_CHARACTER>(PacketType.WorldClientSelectCharacter));
    }

    private TestClient Anonymous()
    {
        var client = _server.Connect(0);
        client.Session.CharacterId = null;

        return client;
    }

    private async Task<TestClient> SignedInStrangerAsync()
    {
        var stranger = Anonymous();
        stranger.Session.AccountId = (await _server.CharacterAsync(await _server.CreateCharacterAsync())).AccountId;

        return stranger;
    }

    private PacketRouter GatewayRouter() =>
        new("Gateway", Catalog.Gateway, _server.Get<IServiceScopeFactory>(), NullLogger.Instance, requiresAuth: true);

    private static Task DispatchAsync(PacketRouter router, TestClient client, PacketType type, IMessage message)
    {
        var frame = new PacketFrame((ushort)type, 0, 0, 0, 0, message.ToByteArray());

        return router.DispatchAsync(client.Session, frame);
    }
}
