using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Accounts;
using Mistgate.Server.Http.Auth;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Auth;

/// <summary>
/// The account endpoints the client signs in with: /auth/checkAuthVerify (guest sign-in: a new install gets a new
/// account, a known DeviceID restores it) and /auth/loginCheck (automatic re-login with the DeviceID and the TokenID the
/// server handed out). Neither lets the request choose which kind of account it reaches.
/// </summary>
public sealed class HttpGuestLoginTests : IAsyncLifetime
{
    private AdminTestHost _host = null!;

    private HttpClient _http = null!;

    public async Task InitializeAsync()
    {
        _host = await AdminTestHost.StartAsync(endpoints: app =>
        {
            new CheckAuthVerifyEndpoint().Map(app);
            new LoginCheckEndpoint().Map(app);
        });
        _http = _host.App.GetTestClient();
    }

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [GameDataFact]
    public async Task A_new_install_signs_in_as_guest_and_logs_in_again_with_its_device_and_token()
    {
        var signIn = await PostAsync("/auth/checkAuthVerify", new { Channel = "guest", DeviceID = "" });
        var deviceId = signIn.GetProperty("DeviceID").GetString()!;
        var tokenId = signIn.GetProperty("TokenID").GetString()!;
        var playerKey = signIn.GetProperty("PlayerKey").GetString()!;

        var returning = await PostAsync("/auth/checkAuthVerify", new { Channel = "guest", DeviceID = deviceId });
        var relogin = await PostAsync("/auth/loginCheck", new { Channel = "guest", DeviceID = deviceId, TokenID = tokenId });

        Assert.Equal("200", signIn.GetProperty("Code").GetString());
        Assert.Equal(playerKey, returning.GetProperty("PlayerKey").GetString());
        Assert.Equal(playerKey, relogin.GetProperty("PlayerKey").GetString());
        Assert.True(signIn.GetProperty("isHumanVerified").GetBoolean());
        Assert.True(relogin.GetProperty("isHumanVerified").GetBoolean());
    }

    [GameDataFact]
    public async Task Login_check_with_a_null_token_is_refused_not_failed()
    {
        var signIn = await PostAsync("/auth/checkAuthVerify", new { Channel = "guest", DeviceID = "" });
        var deviceId = signIn.GetProperty("DeviceID").GetString()!;

        var response = await _http.PostAsync("/auth/loginCheck",
            JsonContent.Create(new { Channel = "guest", DeviceID = deviceId, TokenID = (string?)null }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await response.Content.ReadFromJsonAsync<JsonElement>()).TryGetProperty("PlayerKey", out _));
    }

    [GameDataFact]
    public async Task Login_check_without_the_issued_token_sends_the_client_back_to_guest_sign_in()
    {
        var signIn = await PostAsync("/auth/checkAuthVerify", new { Channel = "guest", DeviceID = "" });
        var deviceId = signIn.GetProperty("DeviceID").GetString()!;

        var withoutToken = await PostAsync("/auth/loginCheck", new { Channel = "guest", DeviceID = deviceId, TokenID = "" });
        var nullToken = await PostAsync("/auth/loginCheck", new { Channel = "guest", DeviceID = deviceId, TokenID = (string?)null });
        var wrongToken = await PostAsync("/auth/loginCheck", new { Channel = "guest", DeviceID = deviceId, TokenID = "00" });
        var unknownDevice = await PostAsync("/auth/loginCheck", new { Channel = "guest", DeviceID = "unknown", TokenID = "00" });

        Assert.All([withoutToken, nullToken, wrongToken, unknownDevice], reply =>
        {
            Assert.Equal(LoginCheckEndpoint.SignInAgain, reply.GetProperty("Code").GetString());
            Assert.False(reply.TryGetProperty("PlayerKey", out _));
        });
    }

    [GameDataTheory]
    [InlineData("test", "victim@example.com", "test:victim@example.com")]
    [InlineData("sdk1", "42", "sdk1:42")]
    [InlineData("recovered", "7", "recovered:7")]
    [InlineData("device", "abc", "device:abc")]
    [InlineData("google", "token", "google:token")]
    public async Task No_request_reaches_an_account_of_another_kind(string channel, string value, string login)
    {
        var victim = await SeedAsync(login);

        var bySignIn = await PostAsync("/auth/checkAuthVerify", new { Channel = channel, DeviceID = value, AccessToken = value });
        var byLoginCheck = await PostAsync("/auth/loginCheck", new { Channel = channel, DeviceID = value, TokenID = "" });

        Assert.NotEqual(victim.PlayerKey, PlayerKeyOf(bySignIn));
        Assert.NotEqual(victim.PlayerKey, PlayerKeyOf(byLoginCheck));
    }

    [GameDataFact]
    public async Task A_provider_sign_in_that_cannot_be_verified_is_refused()
    {
        var accountsBefore = await _host.WithDbAsync(db => db.Accounts.CountAsync());

        var reply = await PostAsync("/auth/checkAuthVerify", new { Channel = "steam", AccessToken = "token", DeviceID = "" });

        Assert.NotEqual("200", reply.GetProperty("Code").GetString());
        Assert.Equal(accountsBefore, await _host.WithDbAsync(db => db.Accounts.CountAsync()));
    }

    private static string? PlayerKeyOf(JsonElement reply) =>
        reply.TryGetProperty("PlayerKey", out var key) ? key.GetString() : null;

    private Task<Account> SeedAsync(string login) =>
        _host.WithDbAsync(async db =>
        {
            var account = new Account { Login = login, PlayerKey = Guid.NewGuid().ToString("N") };
            db.Accounts.Add(account);
            await db.SaveChangesAsync();

            return account;
        });

    private async Task<JsonElement> PostAsync(string path, object body)
    {
        var response = await _http.PostAsync(path, JsonContent.Create(body));

        return (await response.Content.ReadFromJsonAsync<JsonElement>()).Clone();
    }
}
