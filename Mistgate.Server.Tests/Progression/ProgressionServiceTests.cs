using Mistgate.Config;
using Mistgate.Game.Characters;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Progression;

/// <summary>
/// Exp and level-ups (ProgressionService) against the real LEVEL table (Warrior: ReqExp 100, 240, 700, ...).
/// </summary>
public sealed class ProgressionServiceTests : IAsyncLifetime
{
    private const int Warrior = 1;
    private const long ReqLevel1 = 100;
    private const long ReqLevel2 = 240;
    private const long ReqLevel3 = 700;

    private TestServer _server = null!;

    public async Task InitializeAsync() => _server = await TestServer.StartAsync();

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private static async Task<int> AddExpAsync(TestClient client, long exp)
    {
        var level = 0;

        await client.RunAsync<ProgressionService>(async (progression, ctx) =>
        {
            level = await progression.AddExpAsync(ctx, client.CharacterId, exp);
        });

        return level;
    }

    [GameDataFact]
    public async Task Exp_below_the_next_level_accumulates_and_is_reported_as_a_gain()
    {
        var client = _server.Connect(await _server.CreateCharacterAsync(Warrior));

        var level = await AddExpAsync(client, ReqLevel1 - 1);

        Assert.Equal(1, level);
        var character = await _server.CharacterAsync(client.CharacterId);
        Assert.Equal((1, ReqLevel1 - 1), (character.Level, character.Exp));
        var gain = Assert.Single(client.Received<_packet_s_gainexp>(PacketType.GameClientGainExp));
        Assert.Equal(ReqLevel1 - 1, gain.Exp);
        Assert.Empty(client.Received<GAME_CLIENT_LEVEL_UP>(PacketType.GameClientLevelUp));
    }

    [GameDataFact]
    public async Task Exp_carries_over_several_levels_and_keeps_the_rest()
    {
        var client = _server.Connect(await _server.CreateCharacterAsync(Warrior));

        var level = await AddExpAsync(client, ReqLevel1 + ReqLevel2 + 5);

        Assert.Equal(3, level);
        var character = await _server.CharacterAsync(client.CharacterId);
        Assert.Equal((3, 5L), (character.Level, character.Exp));
        var levelUp = Assert.Single(client.Received<GAME_CLIENT_LEVEL_UP>(PacketType.GameClientLevelUp));
        Assert.Equal((3, 5UL), (levelUp.Level, levelUp.Exp));
    }

    [GameDataFact]
    public async Task The_operator_level_cap_stops_levels_and_exp_at_the_caps_requirement()
    {
        await using var capped = await TestServer.StartAsync(new ServerConfig { LevelCap = 3 });
        var client = capped.Connect(await capped.CreateCharacterAsync(Warrior));

        var level = await AddExpAsync(client, 1_000_000);

        Assert.Equal(3, level);
        var character = await capped.CharacterAsync(client.CharacterId);
        Assert.Equal((3, ReqLevel3), (character.Level, character.Exp));
        var gain = Assert.Single(client.Received<_packet_s_gainexp>(PacketType.GameClientGainExp));
        Assert.Equal(ReqLevel1 + ReqLevel2 + ReqLevel3, gain.Exp);
    }

    [GameDataFact]
    public async Task No_exp_changes_nothing_and_sends_nothing()
    {
        var client = _server.Connect(await _server.CreateCharacterAsync(Warrior));

        var level = await AddExpAsync(client, 0);

        Assert.Equal(1, level);
        var character = await _server.CharacterAsync(client.CharacterId);
        Assert.Equal(0, character.Exp);
        Assert.Empty(client.Sent);
    }
}
