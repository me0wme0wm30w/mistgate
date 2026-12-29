using Microsoft.EntityFrameworkCore;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Enter;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Stats;

/// <summary>
/// A player changing zones keeps its per-player clocks and its live vitals: regeneration goes on in the new zone, the
/// player stays findable throughout and its new entity starts with the old one's HP; leaving the game stops the tracking.
/// </summary>
public sealed class ZoneChangeRegenTests : IAsyncLifetime
{
    private const int FirstStage = 101003010;
    private const int SecondStage = 300330;

    private TestServer _server = null!;
    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync(level: 50));
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private WorldService World => _server.Get<WorldService>();

    private VitalsRegenRegistry Vitals => _server.Get<VitalsRegenRegistry>();

    private async Task<PlayerEntity> EnterAsync(int stageId)
    {
        await _client.EnterWorldAsync(stageId, 0, 0);

        var player = World.Find(_client.CharacterId)!;
        player.MaxHp = 10_000;
        player.Hp = 1;

        return player;
    }

    private static CharacterStats Stats() =>
        new(1, 50, new Dictionary<int, long> { [StatusId.MaxHp] = 10_000, [StatusId.HpRecovery] = 100 }, 0);

    [GameDataFact]
    public async Task Regeneration_goes_on_after_a_warp()
    {
        var before = await EnterAsync(FirstStage);
        Vitals.Update(_client.CharacterId, Stats(), 0, 0, rage: 0, stageId: FirstStage);

        var after = await EnterAsync(SecondStage);

        Assert.NotSame(before, after);
        Assert.False(World.ZoneFor(FirstStage).Players.ContainsKey(_client.CharacterId));
        Assert.Same(after, World.ZoneFor(SecondStage).Players[_client.CharacterId]);
        Assert.NotNull(Vitals.Find(_client.CharacterId));

        await Vitals.TickAsync();

        Assert.Equal(101, after.Hp);
        Assert.True(Vitals.Find(_client.CharacterId)!.Rage > 0);
        Assert.Equal(SecondStage, Vitals.Find(_client.CharacterId)!.RageStageId);
    }

    [GameDataFact]
    public async Task Leaving_the_game_stops_the_tracking()
    {
        var player = await EnterAsync(FirstStage);
        Vitals.Update(_client.CharacterId, Stats(), 0, 0, rage: 0, stageId: FirstStage);

        await World.LeaveAsync(player, reason: 0);

        Assert.Null(World.Find(_client.CharacterId));
        Assert.Null(Vitals.Find(_client.CharacterId));
    }

    [GameDataFact]
    public async Task A_warp_keeps_the_live_hp_of_a_damaged_player()
    {
        await _server.WithDbAsync(db => db.Characters
            .Where(character => character.Id == _client.CharacterId)
            .ExecuteUpdateAsync(set => set
                .SetProperty(character => character.Location.StageId, FirstStage)
                .SetProperty(character => character.Vitals.Hp, 5_000)));

        await _client.SendAsync<EndLoadingHandler>(new _packet_c_endLoading());
        var before = World.Find(_client.CharacterId)!;
        Assert.Equal(5_000, before.Hp);

        before.Hp = 1_234;
        await _client.SendAsync<EndLoadingHandler>(new _packet_c_endLoading());

        var after = World.Find(_client.CharacterId)!;
        Assert.NotSame(before, after);
        Assert.Equal(1_234, after.Hp);
    }
}
