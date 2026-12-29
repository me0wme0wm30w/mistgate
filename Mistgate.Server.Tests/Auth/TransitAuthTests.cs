using Microsoft.EntityFrameworkCore;
using Mistgate.Game;
using Mistgate.Game.Auth;
using Mistgate.Game.Runtime;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.ServerChange;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Auth;

/// <summary>
/// CLIENT_GAME_TRANS_SERVER_AUTH (arrival) and CLIENT_GAME_TRANS_SERVER_RETURN_AUTH (back home) on a new Gateway socket:
/// they log in only the client that holds the account's world-select key from its login, and like a login they are
/// refused while the server drains and for a banned account.
/// </summary>
public sealed class TransitAuthTests : IAsyncLifetime
{
    private const int VisitedWorld = 2;

    private TestServer _server = null!;

    private long _accountId;

    private long _characterId;

    private string _heldKey = "";

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _characterId = await _server.CreateCharacterAsync();

        var character = await _server.CharacterAsync(_characterId);
        _accountId = character.AccountId;
        // The client presents the world-select key it got at login (character 0), like on every Gateway login.
        _heldKey = await _server.Get<AuthTickets>().IssueAsync(_accountId, worldId: 1);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [GameDataFact]
    public async Task A_return_without_the_held_key_is_refused()
    {
        var bare = await ReturnAuthAsync("");
        await IssueTransitAsync(TransServerType.Return);
        var transitOnly = await ReturnAuthAsync("");

        Assert.NotEqual(0, Result(bare));
        Assert.NotEqual(0, Result(transitOnly));
        Assert.Null(transitOnly.Session.AccountId);
    }

    [GameDataFact]
    public async Task A_return_with_the_held_key_comes_home()
    {
        await IssueTransitAsync(TransServerType.Return);

        var client = await ReturnAuthAsync(_heldKey);

        Assert.Equal(0, Result(client));
        Assert.Equal(_accountId, client.Session.AccountId);
    }

    [GameDataFact]
    public async Task A_return_after_a_restart_needs_only_the_held_key()
    {
        Assert.Equal(0, Result(await ReturnAuthAsync(_heldKey)));
    }

    [GameDataFact]
    public async Task An_arrival_needs_its_transit_and_the_held_key()
    {
        var noTransit = await ArrivalAuthAsync(_heldKey);
        await IssueTransitAsync(TransServerType.Expedition);
        var noKey = await ArrivalAuthAsync("");
        var arrived = await ArrivalAuthAsync(_heldKey);

        Assert.NotEqual(0, Result(noTransit));
        Assert.NotEqual(0, Result(noKey));
        Assert.Equal(0, Result(arrived));
        Assert.Equal(VisitedWorld, arrived.Session.WorldId);
    }

    [GameDataFact]
    public async Task A_banned_account_is_refused()
    {
        await IssueTransitAsync(TransServerType.Expedition);
        await _server.WithDbAsync(async db =>
        {
            var account = await db.Accounts.SingleAsync(candidate => candidate.Id == _accountId);
            account.BannedUntil = DateTime.UtcNow.AddHours(1);
            await db.SaveChangesAsync();
        });

        Assert.Equal((int)PacketError.AuthAccountBlock, Result(await ArrivalAuthAsync(_heldKey)));
        Assert.Equal((int)PacketError.AuthAccountBlock, Result(await ReturnAuthAsync(_heldKey)));
    }

    [GameDataFact]
    public async Task A_draining_server_refuses_trans_server_logins()
    {
        await IssueTransitAsync(TransServerType.Expedition);
        await _server.Get<ServerDrainRegistry>().BeginAsync();

        Assert.Equal((int)PacketError.AuthErrorServerChecking, Result(await ArrivalAuthAsync(_heldKey)));
        Assert.Equal((int)PacketError.AuthErrorServerChecking, Result(await ReturnAuthAsync(_heldKey)));
    }

    private Task IssueTransitAsync(TransServerType type) =>
        _server.Get<WorldRegistry>().IssueTransitAsync(
            new WorldTransit(_accountId, _characterId, type, VisitedWorld, UnixTime.Now));

    private Task<TestClient> ArrivalAuthAsync(string key) => AuthAsync<TransServerAuthHandler>(key);

    private Task<TestClient> ReturnAuthAsync(string key) => AuthAsync<TransServerReturnAuthHandler>(key);

    private async Task<TestClient> AuthAsync<THandler>(string key) where THandler : IPacketHandler
    {
        var client = _server.Connect(0);
        client.Session.CharacterId = null;
        await client.SendAsync<THandler>(new _packet_c_auth { AccountUid = (ulong)_accountId, AuthKey = key });

        return client;
    }

    private static int Result(TestClient client) =>
        Assert.Single(client.Received<_packet_s_auth>(PacketType.GameClientAuth)).Result;
}
