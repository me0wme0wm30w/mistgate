using Mistgate.Domain.Characters;
using Mistgate.Game.WorldServers;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.WorldServers;

/// <summary>
/// The world lists of server change and expedition show how many characters the requesting account has on each
/// world, never the characters of other accounts.
/// </summary>
public sealed class WorldCharacterCountTests : IAsyncLifetime
{
    private TestServer _server = null!;

    private int _worldId;

    private Character _requester = null!;

    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _worldId = _server.Get<WorldRegistry>().Default.Id;

        var requesterId = await CreateOnWorldAsync();
        await CreateOnWorldAsync();
        await CreateOnWorldAsync();

        _requester = await _server.CharacterAsync(requesterId);
        _client = _server.Connect(requesterId);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    /// <summary>A character on a new account, placed on the default world.</summary>
    private async Task<long> CreateOnWorldAsync()
    {
        var characterId = await _server.CreateCharacterAsync();

        await _server.WithDbAsync(async db =>
        {
            var character = await db.Characters.FindAsync(characterId);
            character!.WorldId = _worldId;
            await db.SaveChangesAsync();
        });

        return characterId;
    }

    [GameDataFact]
    public async Task The_server_change_list_counts_only_the_accounts_own_characters()
    {
        var count = 0;

        await _client.RunAsync<ServerChangeService>(async (serverChange, _) =>
        {
            var list = await serverChange.WorldListAsync(_requester);
            count = list.WorldList.Single(world => world.WorldId == _worldId).CharacterCount;
        });

        Assert.Equal(1, count);
    }

    [GameDataFact]
    public async Task The_expedition_list_counts_only_the_accounts_own_characters()
    {
        var count = 0;

        await _client.RunAsync<ExpeditionService>(async (expedition, _) =>
        {
            var list = await expedition.ExpeditionWorldListAsync(_requester);
            count = list.ExpeditionList.Single(world => world.WorldId == _worldId).CharacterCount;
        });

        Assert.Equal(1, count);
    }
}
