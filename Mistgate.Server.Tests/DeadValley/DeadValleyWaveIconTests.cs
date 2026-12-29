using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.DeadValley;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.DeadValley;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.DeadValley;

/// <summary>
/// The minimap icons of a Dead Valley battle: a moment's icon goes once its bosses are dead, a Great Lightning Circle
/// icon gives way to the next phase's, and a fighter joining late is shown the icons on the map
/// (also when it asks for them).
/// </summary>
public sealed class DeadValleyWaveIconTests : IAsyncLifetime
{
    private const int SmallBossWave = 660, FirstLightning = 480, SecondLightning = 240;

    private TestServer _server = null!;

    private TestClient _first = null!;

    private Zone _zone = null!;

    private int _infoId;

    private bool _populated;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _first = _server.Connect(await _server.CreateCharacterAsync(classId: 1));

        var rules = _server.Get<DeadValleyRulesRegistry>();
        _populated = rules.Info is not null && _server.Get<DeadValleyWaveRulesRegistry>().Bosses.Count > 0;
        _infoId = rules.Info?.Int("InfoId") ?? 0;
        _zone = DeadValleyEntry.SharedZone(_server, _first.CharacterId);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private DeadValleyWaveRegistry Waves => _server.Get<DeadValleyWaveRegistry>();

    private DeadValleyBattle Battle => _server.Get<DeadValleyBattleRegistry>().Battles.Single(battle => battle.ZoneUid == _zone.Uid);

    private int Row(int remaining) =>
        _server.Get<DeadValleyWaveRulesRegistry>().Waves(_infoId).Single(wave => wave.RemainingSeconds == remaining).RowId;

    private List<int> Removed(TestClient client) =>
        client.Received<GAME_CLIENT_MINIMAP_OBJECT_DEL>(PacketType.GameClientMinimapObjectDel)
            .SelectMany(removed => removed.ObjectIdList)
            .ToList();

    [GameDataFact]
    public async Task A_moment_icon_goes_once_all_its_bosses_are_dead()
    {
        if (!_populated) return;

        await DeadValleyEntry.EnterAsync(_server, _first, _zone, 1);
        await Waves.TickAsync(Battle.EndsAt - 700);
        await Waves.TickAsync(Battle.EndsAt - SmallBossWave);

        var bosses = _zone.Monsters.Values.Where(monster => monster.MonsterId / 10 == 141000).ToList();
        Assert.Equal(5, bosses.Count);
        Assert.Contains(Row(SmallBossWave), Waves.Icons(_zone.Uid)!);

        bosses.Skip(1).ToList().ForEach(boss => boss.Hp = 0);
        await Waves.TickAsync(Battle.EndsAt - SmallBossWave + 1);

        Assert.Empty(Removed(_first));
        Assert.Contains(Row(SmallBossWave), Waves.Icons(_zone.Uid)!);

        bosses[0].Hp = 0;
        await Waves.TickAsync(Battle.EndsAt - SmallBossWave + 2);

        Assert.Equal([Row(SmallBossWave)], Removed(_first));
        Assert.DoesNotContain(Row(SmallBossWave), Waves.Icons(_zone.Uid)!);
    }

    [GameDataFact]
    public async Task A_lightning_icon_gives_way_to_the_next_phase()
    {
        if (!_populated) return;

        await DeadValleyEntry.EnterAsync(_server, _first, _zone, 1);
        await Waves.TickAsync(Battle.EndsAt - FirstLightning);

        Assert.Contains(Row(FirstLightning), Waves.Icons(_zone.Uid)!);
        Assert.Empty(Removed(_first));

        await Waves.TickAsync(Battle.EndsAt - SecondLightning);

        Assert.Equal([Row(FirstLightning)], Removed(_first));
        Assert.Contains(Row(SecondLightning), Waves.Icons(_zone.Uid)!);
        Assert.DoesNotContain(Row(FirstLightning), Waves.Icons(_zone.Uid)!);
    }

    [GameDataFact]
    public async Task A_fighter_joining_late_is_shown_the_icons_on_the_map()
    {
        if (!_populated) return;

        await DeadValleyEntry.EnterAsync(_server, _first, _zone, 1);
        await Waves.TickAsync(Battle.EndsAt - 700);
        await Waves.TickAsync(Battle.EndsAt - SmallBossWave);

        var late = _server.Connect(await _server.CreateCharacterAsync(classId: 2));
        await DeadValleyEntry.EnterAsync(_server, late, _zone, 2);

        var shown = Assert.Single(late.Received<GAME_CLIENT_MINIMAP_OBJECT_ADD>(PacketType.GameClientMinimapObjectAdd));
        Assert.Equal([Row(SmallBossWave)], shown.ObjectIdList);

        late.ClearSent();
        await late.SendAsync<MinimapObjectListHandler>(new CLIENT_GAME_MINIMAP_OBJECT_LIST());

        var listed = Assert.Single(late.Received<GAME_CLIENT_MINIMAP_OBJECT_ADD>(PacketType.GameClientMinimapObjectAdd));
        Assert.Equal([Row(SmallBossWave)], listed.ObjectIdList);
    }

    [GameDataFact]
    public async Task A_beaten_boss_or_stone_never_comes_back_on_its_own()
    {
        if (!_populated) return;

        await DeadValleyEntry.EnterAsync(_server, _first, _zone, 1);
        await Waves.TickAsync(Battle.EndsAt - 700);
        await Waves.TickAsync(Battle.EndsAt - SmallBossWave);

        var boss = _zone.Monsters.Values.First(monster => monster.MonsterId / 10 == 141000);
        var stone = _zone.Monsters.Values.First(monster => monster.MonsterId is >= 1440001 and <= 1440004);

        foreach (var beaten in new[] { boss, stone })
        {
            beaten.Hp = 0;
            beaten.DiedAt = DateTime.UtcNow;
            Assert.False(MonsterSpawnRegistry.StepDead(_zone, beaten, beaten.DiedAt.AddDays(1), []));
        }

        Assert.Equal(4, _zone.Monsters.Values.Count(monster => monster.MonsterId / 10 == 141000 && !monster.Dead));
    }
}
