using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Google.Protobuf;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using TestServer = Mistgate.Server.Tests.Infrastructure.TestServer;
using Microsoft.Extensions.DependencyInjection;
using Mistgate.Game.Auth;
using Mistgate.Net;
using Mistgate.Net.Crypto;
using Mistgate.Net.Handling;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Gateway;
using Mistgate.Server.Http;
using Mistgate.Server.Http.Auth;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Auth;

/// <summary>
/// A login writes no credential to the log: HTTP sign-in bodies and replies' keys, and the keys in Front and Gateway
/// packets are masked, while the rest of what is logged stays for debugging.
/// </summary>
public sealed class CredentialLoggingTests
{
    private static readonly HandlerCatalog Catalog = new(typeof(GameAuthHandler).Assembly);

    [GameDataFact]
    public async Task An_http_guest_sign_in_logs_no_device_id_or_token()
    {
        var log = new CapturedLog();
        await using var host = await AdminTestHost.StartAsync(
            endpoints: app =>
            {
                new CheckAuthVerifyEndpoint().Map(app);
                new LoginCheckEndpoint().Map(app);
            },
            middleware: app => app.UseRequestLogging(log));
        var http = host.App.GetTestClient();

        var signIn = await PostAsync(http, "/auth/checkAuthVerify", new { Channel = "guest", DeviceID = "" });
        var deviceId = signIn.GetProperty("DeviceID").GetString()!;
        var tokenId = signIn.GetProperty("TokenID").GetString()!;
        await PostAsync(http, "/auth/loginCheck", new { Channel = "guest", DeviceID = deviceId, TokenID = tokenId });

        Assert.Contains("/auth/loginCheck", log.Text);
        Assert.DoesNotContain(deviceId, log.Text);
        Assert.DoesNotContain(tokenId, log.Text);
    }

    [Fact]
    public void Credentials_in_a_query_string_are_masked_and_the_rest_is_kept()
    {
        var logged = LogRedaction.Query("?playerkey=88aa4c5464cf&lang=en&VerifyID=ZTg0NTI4==");

        Assert.Equal("?playerkey=***&lang=en&VerifyID=***", logged);
        Assert.Equal("", LogRedaction.Query(""));
    }

    [GameDataFact]
    public async Task Front_and_gateway_logins_log_no_player_key_or_auth_key()
    {
        await using var server = await TestServer.StartAsync();
        var account = (await server.CharacterAsync(await server.CreateCharacterAsync())).AccountId;
        var playerKey = await server.WithDbAsync(db => Task.FromResult(db.Accounts.Single(row => row.Id == account).PlayerKey));
        var worldKey = await server.Get<AuthTickets>().IssueAsync(account, worldId: 1);
        var log = new CapturedLog();
        var session = new Session(new MemoryStream(), "Test", "test", new PacketCipherKey(new byte[16]), log);
        var scopes = server.Get<IServiceScopeFactory>();

        await DispatchAsync(new PacketRouter("Front", Catalog.Front, scopes, log), session,
            PacketType.ClientFrontServiceAuth, new CLIENT_FRONT_SERVICE_AUTH { PlayerKey = playerKey, TokenId = "token-1234" });
        await DispatchAsync(new PacketRouter("Gateway", Catalog.Gateway, scopes, log, requiresAuth: true), session,
            PacketType.ClientGameAuth, new _packet_c_auth { AccountUid = (ulong)account, AuthKey = worldKey });

        Assert.Contains("CLIENT_FRONT_SERVICE_AUTH", log.Text);
        Assert.Contains("GAME_CLIENT_AUTH", log.Text);
        Assert.DoesNotContain(playerKey, log.Text);
        Assert.DoesNotContain("token-1234", log.Text);
        Assert.DoesNotContain(worldKey, log.Text);
    }

    private static Task DispatchAsync(PacketRouter router, Session session, PacketType type, IMessage message) =>
        router.DispatchAsync(session, new PacketFrame((ushort)type, 0, 0, 0, 0, message.ToByteArray()));

    private static async Task<JsonElement> PostAsync(HttpClient http, string path, object body)
    {
        // A sized body, as the client sends it (Content-Length set).
        var content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        var response = await http.PostAsync(path, content);

        return (await response.Content.ReadFromJsonAsync<JsonElement>()).Clone();
    }
}
