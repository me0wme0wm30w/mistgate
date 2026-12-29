using Microsoft.EntityFrameworkCore;
using Mistgate.Config;
using Mistgate.Game.Auth;
using Mistgate.Game.Runtime;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Sync;
using Mistgate.Server.Handlers.Gateway;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Auth;

/// <summary>
/// A reconnect after a dropped connection (CLIENT_GAME_REQUEST_RECONNECT, then CLIENT_GAME_RECONNECT_SYNC) resumes the
/// session only for an account that could log in now: not while the server drains, not for a banned account, and not
/// with a key handed out before an operator kick or ban.
/// </summary>
public sealed class ReconnectRefusalTests : IAsyncLifetime
{
    private TestServer _server = null!;

    private long _characterId;

    private long _accountId;

    private string _key = "";

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _characterId = await _server.CreateCharacterAsync();

        var character = await _server.CharacterAsync(_characterId);
        _accountId = character.AccountId;
        _key = await _server.Get<AuthTickets>().IssueAsync(character.AccountId, character.Id, character.WorldId);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [GameDataFact]
    public async Task A_valid_key_resumes_the_session()
    {
        var client = await ReconnectAsync();

        Assert.Single(client.Received<_packet_game_client_reconnect_complete>(PacketType.GameClientReconnectComplete));
        Assert.Equal(_characterId, client.Session.CharacterId);
    }

    [GameDataFact]
    public async Task A_key_handed_out_on_a_visited_world_resumes_the_session()
    {
        var visitedWorld = _server.Get<ServerConfig>().ConquerWorldId;
        _key = await _server.Get<AuthTickets>().IssueAsync(_accountId, _characterId, visitedWorld);

        var client = await ReconnectAsync();

        Assert.Single(client.Received<_packet_game_client_reconnect_complete>(PacketType.GameClientReconnectComplete));
        Assert.Equal(_accountId, client.Session.AccountId);
    }

    [GameDataFact]
    public async Task A_banned_account_is_refused()
    {
        await UpdateAccountAsync(account => account.BannedUntil = DateTime.UtcNow.AddHours(1));

        Assert.Equal((int)PacketError.AuthAccountBlock, RefusalOf(await ReconnectAsync()));
    }

    [GameDataFact]
    public async Task A_draining_server_drops_reconnects_without_an_answer_so_the_client_retries()
    {
        await _server.Get<ServerDrainRegistry>().BeginAsync();

        var client = await ReconnectAsync();

        Assert.Empty(client.Sent);
        Assert.True(client.Session.CloseRequested);
        Assert.Null(client.Session.AccountId);
    }

    [GameDataFact]
    public async Task A_key_handed_out_before_a_kick_no_longer_reconnects()
    {
        await UpdateAccountAsync(account => account.KeysRevokedAt = DateTime.UtcNow);

        Assert.Equal((int)PacketError.LoginReconnectWrongAuthkeyUser, RefusalOf(await ReconnectAsync()));
    }

    [GameDataFact]
    public async Task A_banned_account_is_not_brought_back_into_the_world_by_the_sync()
    {
        var client = await ReconnectAsync();
        await UpdateAccountAsync(account => account.BannedUntil = DateTime.UtcNow.AddHours(1));
        client.ClearSent();

        await client.SendAsync<ReconnectSyncHandler>(new CLIENT_GAME_RECONNECT_SYNC());

        Assert.Empty(client.Received<GAME_CLIENT_WARP_READY>(PacketType.GameClientWarpReady));
        Assert.True(client.Session.CloseRequested);
    }

    [GameDataFact]
    public async Task A_kick_after_the_reconnect_keeps_the_sync_from_bringing_the_character_back()
    {
        var client = await ReconnectAsync();
        await UpdateAccountAsync(account => account.KeysRevokedAt = DateTime.UtcNow.AddSeconds(1));
        client.ClearSent();

        await client.SendAsync<ReconnectSyncHandler>(new CLIENT_GAME_RECONNECT_SYNC());

        Assert.Empty(client.Received<GAME_CLIENT_WARP_READY>(PacketType.GameClientWarpReady));
        Assert.True(client.Session.CloseRequested);
    }

    private async Task<TestClient> ReconnectAsync()
    {
        var client = _server.Connect(0);
        client.Session.CharacterId = null;
        await client.SendAsync<RequestReconnectHandler>(new _packet_client_game_request_reconnect
        {
            ReconnectUserUid = (ulong)_characterId,
            AuthKey = _key,
        });

        return client;
    }

    private static int RefusalOf(TestClient client)
    {
        var refusal = client.Received<_packet_game_client_reconnect_result>(PacketType.GameClientReconnectResult);

        Assert.Null(client.Session.AccountId);

        return Assert.Single(refusal).ErrorId;
    }

    private Task UpdateAccountAsync(Action<Domain.Accounts.Account> change) =>
        _server.WithDbAsync(async db =>
        {
            var account = await db.Accounts.SingleAsync(candidate => candidate.Id == _accountId);
            change(account);
            await db.SaveChangesAsync();
        });
}
