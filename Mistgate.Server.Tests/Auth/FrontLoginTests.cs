using Microsoft.EntityFrameworkCore;
using Mistgate.Config;
using Mistgate.Domain.Accounts;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Front;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Auth;

/// <summary>
/// Front login: CLIENT_FRONT_SERVICE_AUTH logs in only with a PlayerKey this server handed out (HTTP
/// /auth/checkAuthVerify or /auth/loginCheck); a guessable login string never reaches another account and no account is
/// created on the Front. The unverified logins (FRONT_AUTH_LOGIN, FRONT_AUTH_LOGIN_TEST) only work with
/// Developer.UnverifiedFrontLogins.
/// </summary>
public sealed class FrontLoginTests : IAsyncLifetime
{
    private TestServer _server = null!;

    private Account _victim = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _victim = await _server.WithDbAsync(async db =>
        {
            var account = new Account { Login = "guest:abcd-efgh-ijkl-mnop-QRSTUVWX", PlayerKey = Guid.NewGuid().ToString("N") };
            db.Accounts.Add(account);
            await db.SaveChangesAsync();

            return account;
        });
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [GameDataFact]
    public async Task The_player_key_handed_out_by_the_server_logs_in()
    {
        var client = await ServiceAuthAsync(_victim.PlayerKey);

        var reply = Assert.Single(client.Received<FRONT_CLIENT_SERVICE_AUTH_V3>(PacketType.FrontClientServiceAuthV3));
        Assert.Equal(0, reply.Result);
        Assert.Equal(_victim.Id, client.Session.AccountId);
    }

    [GameDataTheory]
    [InlineData("guest:abcd-efgh-ijkl-mnop-QRSTUVWX")]
    [InlineData("someone@example.com")]
    [InlineData("")]
    public async Task An_unknown_player_key_is_refused_and_creates_nothing(string playerKey)
    {
        var accountsBefore = await AccountCountAsync();

        var client = await ServiceAuthAsync(playerKey);

        var reply = Assert.Single(client.Received<FRONT_CLIENT_SERVICE_AUTH_V3>(PacketType.FrontClientServiceAuthV3));
        Assert.NotEqual(0, reply.Result);
        Assert.Null(client.Session.AccountId);
        Assert.Equal(accountsBefore, await AccountCountAsync());
    }

    [GameDataFact]
    public async Task Unverified_logins_are_refused_unless_the_developer_switch_is_on()
    {
        var sdkLogin = await AuthLoginAsync();
        var testLogin = await AuthLoginTestAsync();

        Assert.NotEqual(0, Assert.Single(sdkLogin.Received<FRONT_CLIENT_AUTH_LOGIN_V3>(PacketType.FrontClientAuthLoginV3)).Result);
        Assert.NotEqual(0, Assert.Single(testLogin.Received<FRONT_CLIENT_AUTH_LOGIN_V3>(PacketType.FrontClientAuthLoginV3)).Result);
        Assert.Null(sdkLogin.Session.AccountId);
        Assert.Null(testLogin.Session.AccountId);

        _server.Get<ServerConfig>().Developer.UnverifiedFrontLogins = true;

        Assert.NotNull((await AuthLoginTestAsync()).Session.AccountId);
    }

    private async Task<TestClient> ServiceAuthAsync(string playerKey)
    {
        var client = _server.Connect(0);
        await client.SendAsync<ServiceAuthHandler>(new CLIENT_FRONT_SERVICE_AUTH { PlayerKey = playerKey, Device = "pc" });

        return client;
    }

    private async Task<TestClient> AuthLoginAsync()
    {
        var client = _server.Connect(0);
        await client.SendAsync<AuthLoginHandler>(new CLIENT_FRONT_AUTH_LOGIN { Email = _victim.Login });

        return client;
    }

    private async Task<TestClient> AuthLoginTestAsync()
    {
        var client = _server.Connect(0);
        await client.SendAsync<AuthLoginTestHandler>(new CLIENT_FRONT_AUTH_LOGIN_TEST { Email = "tester" });

        return client;
    }

    private Task<int> AccountCountAsync() => _server.WithDbAsync(db => db.Accounts.CountAsync());
}
