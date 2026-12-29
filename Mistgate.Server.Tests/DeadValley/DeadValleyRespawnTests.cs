using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.DeadValley;
using Mistgate.Game.World;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.DeadValley;

/// <summary>
/// The valley's scripted monsters (wave bosses, Cintamani Stones) never come back on their own in the shared valley zone:
/// a cleared body leaves the zone, and wave bosses still standing leave with their battle.
/// </summary>
public sealed class DeadValleyRespawnTests : IAsyncLifetime
{
    private const int SmallBossWave = 660;

    private TestServer _server = null!;

    private bool _populated;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _populated = _server.Get<DeadValleyRulesRegistry>().Info is not null
            && _server.Get<DeadValleyWaveRulesRegistry>().StoneSpots.Count > 0;
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [GameDataFact]
    public async Task A_killed_stone_or_boss_stays_dead_in_the_world_zone()
    {
        if (!_populated) return;

        var waveRules = _server.Get<DeadValleyWaveRulesRegistry>();
        var zone = new Zone(88_401, _server.Get<DeadValleyRulesRegistry>().StageId);
        var points = new[] { waveRules.StoneAt(waveRules.StoneSpots[0], 1440001), waveRules.Bosses[0] };

        foreach (var point in points)
        {
            var monster = (await _server.Get<MonsterAiRegistry>().SpawnAsync(zone, point))!;
            monster.Hp = 0;
            monster.DiedAt = DateTime.UtcNow.AddHours(-1);
            monster.Despawned = true;

            Assert.False(MonsterSpawnRegistry.StepDead(zone, monster, DateTime.UtcNow, []));
            Assert.DoesNotContain(monster.Uid, zone.Monsters.Keys);
        }
    }

    [GameDataFact]
    public async Task Wave_bosses_still_standing_leave_when_their_battle_is_gone()
    {
        if (!_populated) return;

        var client = _server.Connect(await _server.CreateCharacterAsync(classId: 1));
        var zone = _server.Get<WorldService>().ZoneFor(_server.Get<DeadValleyRulesRegistry>().StageId);
        await DeadValleyEntry.EnterAsync(_server, client, zone, 1);

        var battles = _server.Get<DeadValleyBattleRegistry>();
        var waves = _server.Get<DeadValleyWaveRegistry>();
        var battle = battles.Battles.Single(battle => battle.ZoneUid == zone.Uid);
        await waves.TickAsync(battle.EndsAt - SmallBossWave);
        Assert.Equal(5, SmallBosses(zone));

        battles.Finish(client.CharacterId);
        await waves.TickAsync(battle.EndsAt);

        Assert.Equal(0, SmallBosses(zone));
    }

    private static int SmallBosses(Zone zone) =>
        zone.Monsters.Values.Count(monster => !monster.Dead && monster.MonsterId / 10 == 141000);
}
