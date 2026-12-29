using Mistgate.Config;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Front;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Auth;

/// <summary>
/// CLIENT_FRONT_SELECT_WORLD refusals use the sign-in codes: a session that has not signed in (AUTH_UNAUTHORIZED), an
/// unknown world (AUTH_ERROR_NOT_EXIST_SELECT_WORLD) and a closed world ("Server under maintenance.") get no key; an open
/// world is accepted.
/// </summary>
public sealed class SelectWorldRefusalTests : IAsyncLifetime
{
    private const int OpenWorld = 1;
    private const int ClosedWorld = 2;
    private const int UnknownWorld = 77;

    private TestServer _server = null!;
    private long _accountId;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync(new ServerConfig
        {
            Worlds =
            [
                new WorldSettings { Id = OpenWorld, Name = "Open" },
                new WorldSettings { Id = ClosedWorld, Name = "Closed", Open = false },
            ],
        });
        _accountId = (await _server.CharacterAsync(await _server.CreateCharacterAsync())).AccountId;
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [GameDataFact]
    public async Task An_open_world_is_accepted_with_a_key()
    {
        var reply = await SelectAsync(_accountId, OpenWorld);

        Assert.Equal(0, reply.Result);
        Assert.NotEmpty(reply.AuthKey);
    }

    [GameDataTheory]
    [InlineData(ClosedWorld, PacketError.AuthErrorServerChecking)]
    [InlineData(UnknownWorld, PacketError.AuthErrorNotExistSelectWorld)]
    public async Task A_world_that_cannot_be_entered_is_refused_with_a_sign_in_notice(int worldId, PacketError expected)
    {
        var reply = await SelectAsync(_accountId, worldId);

        Assert.Equal((int)expected, reply.Result);
        Assert.Empty(reply.AuthKey);
        ErrorClasses.AssertNotice(reply.Result);
    }

    [GameDataFact]
    public async Task A_session_that_has_not_signed_in_is_refused_as_unauthorized()
    {
        var reply = await SelectAsync(accountId: null, OpenWorld);

        Assert.Equal((int)PacketError.AuthUnauthorized, reply.Result);
        Assert.Empty(reply.AuthKey);
        ErrorClasses.AssertNotice(reply.Result);
    }

    private async Task<FRONT_CLIENT_SELECT_WORLD> SelectAsync(long? accountId, int worldId)
    {
        var client = _server.Connect(0);
        client.Session.AccountId = accountId;
        await client.SendAsync<SelectWorldHandler>(new CLIENT_FRONT_SELECT_WORLD { WorldId = (uint)worldId });

        return Assert.Single(client.Received<FRONT_CLIENT_SELECT_WORLD>(PacketType.FrontClientSelectWorld));
    }
}
