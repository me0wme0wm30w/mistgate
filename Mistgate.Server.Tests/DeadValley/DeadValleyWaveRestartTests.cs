using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.DeadValley;
using Mistgate.Game.World;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.DeadValley;

/// <summary>
/// Dead Valley bosses across a restart: the bosses alive when the server stopped stand again with their health while the
/// battle time runs, the beaten ones stay gone, the moment is not repeated and its icon stays; once the battle time is
/// over nothing comes back.
/// </summary>
public sealed class DeadValleyWaveRestartTests : IAsyncLifetime
{
    private const int SmallBossWave = 660;

    private TestServer _server = null!;

    private TestServer? _restarted;

    private TestClient _first = null!;

    private bool _populated;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _first = _server.Connect(await _server.CreateCharacterAsync(classId: 1));
        _populated = _server.Get<DeadValleyRulesRegistry>().Info is not null
                     && _server.Get<DeadValleyWaveRulesRegistry>().Bosses.Count > 0;
    }

    public async Task DisposeAsync()
    {
        if (_restarted is not null)
        {
            await _restarted.DisposeAsync();
        }

        await _server.DisposeAsync();
    }

    private static DeadValleyBattle BattleOf(TestServer server) =>
        server.Get<DeadValleyBattleRegistry>().Battles.Single();

    private static List<MonsterEntity> SmallBosses(Zone zone) =>
        zone.Monsters.Values.Where(monster => monster.MonsterId / 10 == 141000 && !monster.Dead).ToList();

    /// <summary>A battle at its small boss moment: one boss beaten, one at half health; then the server restarts.</summary>
    private async Task<(int Damaged, int HalfHp, long EndsAt)> RestartDuringSmallBossesAsync()
    {
        var zone = DeadValleyEntry.SharedZone(_server, _first.CharacterId);
        await DeadValleyEntry.EnterAsync(_server, _first, zone, 1);
        var waves = _server.Get<DeadValleyWaveRegistry>();
        var endsAt = BattleOf(_server).EndsAt;

        await waves.TickAsync(endsAt - 700);
        await waves.TickAsync(endsAt - SmallBossWave);

        var bosses = SmallBosses(zone);
        bosses[0].Hp = 0;
        bosses[1].Hp = bosses[1].MaxHp / 2;

        _restarted = await _server.SaveAndRestartAsync();

        return (bosses[1].MonsterId, bosses[1].MaxHp / 2, endsAt);
    }

    [GameDataFact]
    public async Task The_living_bosses_stand_again_with_their_health_while_the_battle_runs()
    {
        if (!_populated) return;

        var (damaged, halfHp, endsAt) = await RestartDuringSmallBossesAsync();
        var zone = DeadValleyEntry.SharedZone(_restarted!, _first.CharacterId);
        var waves = _restarted!.Get<DeadValleyWaveRegistry>();

        await waves.TickAsync(endsAt - SmallBossWave + 5);

        var back = SmallBosses(zone);
        Assert.Equal(4, back.Count);
        Assert.Equal(halfHp, back.Single(boss => boss.MonsterId == damaged).Hp);
        Assert.All(back.Where(boss => boss.MonsterId != damaged), boss => Assert.Equal(boss.MaxHp, boss.Hp));

        var row = _restarted!.Get<DeadValleyWaveRulesRegistry>().Waves(BattleOf(_restarted).InfoId)
            .Single(wave => wave.RemainingSeconds == SmallBossWave).RowId;
        Assert.Contains(row, waves.Icons(zone.Uid)!);

        await waves.TickAsync(endsAt - SmallBossWave + 6);
        Assert.Equal(4, SmallBosses(zone).Count);
    }

    [GameDataFact]
    public async Task Nothing_comes_back_once_the_battle_time_is_over()
    {
        if (!_populated) return;

        var (_, _, endsAt) = await RestartDuringSmallBossesAsync();
        var zone = DeadValleyEntry.SharedZone(_restarted!, _first.CharacterId);

        await _restarted!.Get<DeadValleyWaveRegistry>().TickAsync(endsAt + 5);

        Assert.Empty(SmallBosses(zone));
        Assert.Empty(zone.Monsters.Values.Where(monster => monster.MonsterId / 10_000 is 141 or 142 or 143));
        Assert.Empty(zone.Monsters.Values.Where(monster => monster.MonsterId / 10_000 == 140));
    }

    [GameDataFact]
    public async Task A_later_battle_in_the_valley_does_not_inherit_a_saved_battle()
    {
        if (!_populated) return;

        await RestartDuringSmallBossesAsync();
        var zone = DeadValleyEntry.SharedZone(_restarted!, _first.CharacterId);
        _restarted!.Get<DeadValleyBattleRegistry>().Finish(_first.CharacterId);

        var next = _restarted.Connect(await _restarted.CreateCharacterAsync(classId: 2));
        await DeadValleyEntry.EnterAsync(_restarted, next, zone, 2);
        var battle = BattleOf(_restarted);
        battle.EndsAt += 30;

        var waves = _restarted.Get<DeadValleyWaveRegistry>();
        await waves.TickAsync(battle.EndsAt - 700);

        Assert.Empty(SmallBosses(zone));
        Assert.Empty(waves.Icons(zone.Uid)!);

        await waves.TickAsync(battle.EndsAt - SmallBossWave);
        Assert.Equal(5, SmallBosses(zone).Count);
        Assert.Empty(waves.Capture().Where(saved => saved.EndsAt != battle.EndsAt));
    }

    [GameDataFact]
    public async Task A_moment_whose_bosses_all_died_before_the_restart_loses_its_icon()
    {
        if (!_populated) return;

        var zone = DeadValleyEntry.SharedZone(_server, _first.CharacterId);
        await DeadValleyEntry.EnterAsync(_server, _first, zone, 1);
        var endsAt = BattleOf(_server).EndsAt;
        var waves = _server.Get<DeadValleyWaveRegistry>();
        await waves.TickAsync(endsAt - 700);
        await waves.TickAsync(endsAt - SmallBossWave);
        SmallBosses(zone).ForEach(boss => boss.Hp = 0);

        _restarted = await _server.SaveAndRestartAsync();
        var restartedZone = DeadValleyEntry.SharedZone(_restarted, _first.CharacterId);
        var restartedWaves = _restarted.Get<DeadValleyWaveRegistry>();
        await restartedWaves.TickAsync(endsAt - SmallBossWave + 5);

        var row = _restarted.Get<DeadValleyWaveRulesRegistry>().Waves(BattleOf(_restarted).InfoId)
            .Single(wave => wave.RemainingSeconds == SmallBossWave).RowId;
        Assert.DoesNotContain(row, restartedWaves.Icons(restartedZone.Uid)!);
    }
}
