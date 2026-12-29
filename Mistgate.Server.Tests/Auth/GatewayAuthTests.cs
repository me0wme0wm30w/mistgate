using Microsoft.EntityFrameworkCore;
using Mistgate.Game;
using Mistgate.Game.Auth;
using Mistgate.Game.WorldServers;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Gateway;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Auth;

/// <summary>
/// CLIENT_GAME_AUTH on a new Gateway socket: only a key handed out for the account (world select, character select)
/// or the account's pending transit logs in. Keys are signed, so they still work after a server restart.
/// </summary>
public sealed class GatewayAuthTests : IAsyncLifetime
{
    private const int World = 1;

    private TestServer _server = null!;

    private long _accountId;

    private long _characterId;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _characterId = await _server.CreateCharacterAsync();
        _accountId = (await _server.CharacterAsync(_characterId)).AccountId;
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [GameDataTheory]
    [InlineData("")]
    [InlineData("00000000000000000000000000000000")]
    public async Task An_account_id_without_a_valid_key_is_refused(string key)
    {
        var client = await AuthAsync(_server, _accountId, key);

        Assert.Equal((int)PacketError.AuthUnauthorized, Result(client));
        Assert.Null(client.Session.AccountId);
    }

    [GameDataFact]
    public async Task A_world_select_key_logs_the_account_in_on_its_world()
    {
        var key = await _server.Get<AuthTickets>().IssueAsync(_accountId, worldId: World);

        var client = await AuthAsync(_server, _accountId, key);

        Assert.Equal(0, Result(client));
        Assert.Equal(_accountId, client.Session.AccountId);
        Assert.Equal(World, client.Session.WorldId);
    }

    [GameDataFact]
    public async Task Keys_issued_before_a_restart_still_log_in()
    {
        var tickets = _server.Get<AuthTickets>();
        var worldKey = await tickets.IssueAsync(_accountId, worldId: World);
        var characterKey = await tickets.IssueAsync(_accountId, _characterId, World);

        await using var restarted = await _server.RestartAsync();
        var byWorldKey = await AuthAsync(restarted, _accountId, worldKey);
        var byCharacterKey = await AuthAsync(restarted, _accountId, characterKey);

        Assert.Equal(0, Result(byWorldKey));
        Assert.Equal(World, byWorldKey.Session.WorldId);
        Assert.Equal(0, Result(byCharacterKey));
        Assert.Equal(_characterId, byCharacterKey.Session.CharacterId);
    }

    [GameDataFact]
    public async Task Back_to_character_select_logs_in_again_with_the_same_world_select_key()
    {
        var key = await _server.Get<AuthTickets>().IssueAsync(_accountId, worldId: World);

        var login = await AuthAsync(_server, _accountId, key);
        var backToSelect = await AuthAsync(_server, _accountId, key);

        Assert.Equal(0, Result(login));
        Assert.Equal(0, Result(backToSelect));
        Assert.Equal(_accountId, backToSelect.Session.AccountId);
        Assert.Equal(World, backToSelect.Session.WorldId);
    }

    [GameDataFact]
    public async Task A_world_select_key_of_another_account_is_refused()
    {
        var otherAccount = (await _server.CharacterAsync(await _server.CreateCharacterAsync())).AccountId;
        var key = await _server.Get<AuthTickets>().IssueAsync(otherAccount, worldId: World);
        await AuthAsync(_server, otherAccount, key);

        var client = await AuthAsync(_server, _accountId, key);

        Assert.NotEqual(0, Result(client));
        Assert.Null(client.Session.AccountId);
    }

    [GameDataFact]
    public async Task A_character_select_key_logs_in_once()
    {
        var key = await _server.Get<AuthTickets>().IssueAsync(_accountId, _characterId, World);

        var first = await AuthAsync(_server, _accountId, key);
        var replay = await AuthAsync(_server, _accountId, key);

        Assert.Equal(0, Result(first));
        Assert.NotEqual(0, Result(replay));
        Assert.Null(replay.Session.AccountId);
    }

    [GameDataFact]
    public async Task A_key_handed_out_before_a_kick_is_refused()
    {
        var key = await _server.Get<AuthTickets>().IssueAsync(_accountId, worldId: World);
        await _server.WithDbAsync(async db =>
        {
            var account = await db.Accounts.SingleAsync(candidate => candidate.Id == _accountId);
            account.KeysRevokedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        });

        var client = await AuthAsync(_server, _accountId, key);

        Assert.NotEqual(0, Result(client));
        Assert.Null(client.Session.AccountId);
    }

    [GameDataFact]
    public async Task After_a_restart_a_key_of_another_account_is_refused()
    {
        var otherAccount = (await _server.CharacterAsync(await _server.CreateCharacterAsync())).AccountId;
        var key = await _server.Get<AuthTickets>().IssueAsync(otherAccount, worldId: World);

        await using var restarted = await _server.RestartAsync();
        var client = await AuthAsync(restarted, _accountId, key);

        Assert.NotEqual(0, Result(client));
        Assert.Null(client.Session.AccountId);
    }

    [GameDataFact]
    public async Task A_pending_transit_logs_in_only_with_the_key_its_client_holds()
    {
        var heldKey = await HeldKeyAsync(_characterId);
        var otherCharacter = await _server.CreateCharacterAsync();
        var foreignKey = await HeldKeyAsync(otherCharacter);
        await IssueTransitAsync(TransServerType.Expedition, worldId: 2);

        var withoutKey = await AuthAsync(_server, _accountId, "");
        var withForeignKey = await AuthAsync(_server, _accountId, foreignKey);
        var withHeldKey = await AuthAsync(_server, _accountId, heldKey);

        Assert.NotEqual(0, Result(withoutKey));
        Assert.NotEqual(0, Result(withForeignKey));
        Assert.Equal(0, Result(withHeldKey));
        Assert.Equal(_accountId, withHeldKey.Session.AccountId);
        Assert.Equal(2, withHeldKey.Session.WorldId);
    }

    [GameDataFact]
    public async Task A_pending_transit_logs_in_with_the_world_select_key_used_at_login()
    {
        var worldKey = await LoggedInWorldKeyAsync();
        await IssueTransitAsync(TransServerType.Expedition, worldId: 2);

        var client = await AuthAsync(_server, _accountId, worldKey);

        Assert.Equal(0, Result(client));
        Assert.Equal(2, client.Session.WorldId);
    }

    [GameDataFact]
    public async Task A_server_transfer_reconnect_with_the_world_select_key_lands_on_the_target_world()
    {
        var worldKey = await LoggedInWorldKeyAsync();
        await IssueTransitAsync(TransServerType.None, worldId: 2);

        var client = await AuthAsync(_server, _accountId, worldKey);

        Assert.Equal(0, Result(client));
        Assert.Equal(2, client.Session.WorldId);
        Assert.Null(await _server.Get<WorldRegistry>().TransitOfAsync(_accountId));
    }

    [GameDataFact]
    public async Task A_server_transfer_transit_is_used_up_by_its_login()
    {
        var heldKey = await HeldKeyAsync(_characterId);
        await IssueTransitAsync(TransServerType.None, worldId: 2);

        var client = await AuthAsync(_server, _accountId, heldKey);

        Assert.Equal(0, Result(client));
        Assert.Equal(2, client.Session.WorldId);
        Assert.Null(await _server.Get<WorldRegistry>().TransitOfAsync(_accountId));
    }

    [GameDataFact]
    public async Task A_key_handed_out_before_the_pending_transit_keeps_the_transit_world()
    {
        var character = await _server.CharacterAsync(_characterId);
        var selectKey = await _server.Get<AuthTickets>().IssueAsync(_accountId, _characterId, character.WorldId);
        await IssueTransitAsync(TransServerType.Expedition, worldId: 2);

        var client = await AuthAsync(_server, _accountId, selectKey);

        Assert.Equal(0, Result(client));
        Assert.Equal(2, client.Session.WorldId);
        Assert.NotNull(await _server.Get<WorldRegistry>().TransitOfAsync(_accountId));
    }

    [GameDataFact]
    public async Task A_fresh_login_after_a_stale_transit_drops_the_transit()
    {
        var stale = new WorldTransit(_accountId, _characterId, TransServerType.Expedition, 2, UnixTime.Now - 10);
        await _server.Get<WorldRegistry>().IssueTransitAsync(stale);
        var worldKey = await _server.Get<AuthTickets>().IssueAsync(_accountId, worldId: World);

        var client = await AuthAsync(_server, _accountId, worldKey);

        Assert.Equal(0, Result(client));
        Assert.Equal(World, client.Session.WorldId);
        Assert.Null(await _server.Get<WorldRegistry>().TransitOfAsync(_accountId));
    }

    /// <summary>
    /// The character-select key a playing client keeps: handed out at its last select and no longer redeemable (the
    /// client stays on its socket and never redeems it).
    /// </summary>
    private async Task<string> HeldKeyAsync(long characterId)
    {
        var tickets = _server.Get<AuthTickets>();
        var character = await _server.CharacterAsync(characterId);
        var key = await tickets.IssueAsync(character.AccountId, character.Id, character.WorldId);
        await tickets.RedeemAsync(key);

        return key;
    }

    /// <summary>The world-select key the client got at login and already used for its first Gateway login.</summary>
    private async Task<string> LoggedInWorldKeyAsync()
    {
        var key = await _server.Get<AuthTickets>().IssueAsync(_accountId, worldId: World);
        Assert.Equal(0, Result(await AuthAsync(_server, _accountId, key)));

        return key;
    }

    private Task IssueTransitAsync(TransServerType type, int worldId) =>
        _server.Get<WorldRegistry>().IssueTransitAsync(
            new WorldTransit(_accountId, _characterId, type, worldId, UnixTime.Now));

    private static async Task<TestClient> AuthAsync(TestServer server, long accountId, string key)
    {
        var client = server.Connect(0);
        await client.SendAsync<GameAuthHandler>(new _packet_c_auth { AccountUid = (ulong)accountId, AuthKey = key });

        return client;
    }

    private static int Result(TestClient client) =>
        Assert.Single(client.Received<_packet_s_auth>(PacketType.GameClientAuth)).Result;
}
