using Mistgate.Game;
using Mistgate.Game.DeadValley;
using Mistgate.Game.Instances;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.DeadValley;

/// <summary>
/// Dead Valley battle windows: an entrant after the battle time is over starts a new battle with its own schedule, a late
/// entrant fights until the running battle ends, and a fighter away when its battle ended is finished without it.
/// </summary>
public sealed class DeadValleyBattleWindowTests : IAsyncLifetime
{
    private const int LargeBoss = 1430001, SmallBossWave = 660;

    private TestServer _server = null!;

    private TestServer? _restarted;

    private TestClient _first = null!;

    private TestClient _second = null!;

    private Zone _zone = null!;

    private bool _populated;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _first = _server.Connect(await _server.CreateCharacterAsync(classId: 1));
        _second = _server.Connect(await _server.CreateCharacterAsync(classId: 3));

        var rules = _server.Get<DeadValleyRulesRegistry>();
        _populated = rules.Info is not null;
        _zone = _server.Get<WorldService>().CreateInstanceZone(88_601, rules.StageId);
    }

    public async Task DisposeAsync()
    {
        if (_restarted is not null)
        {
            await _restarted.DisposeAsync();
        }

        await _server.DisposeAsync();
    }

    private DeadValleyBattleRegistry Battles => _server.Get<DeadValleyBattleRegistry>();

    private DeadValleyBattle BattleOf(long characterId) =>
        Battles.Battles.Single(battle => battle.Find(characterId) is { Finished: false });

    /// <summary>The first fighter's battle time ran out while it was away (it never came back to the valley).</summary>
    private async Task<DeadValleyBattle> EndedBattleAsync()
    {
        var first = await DeadValleyEntry.EnterAsync(_server, _first, _zone, 1);
        await Battles.OnMonsterKilledAsync(first, LargeBoss);

        var battle = BattleOf(_first.CharacterId);
        battle.EndsAt = UnixTime.Now - 1;

        return battle;
    }

    [GameDataFact]
    public async Task An_entrant_after_the_battle_time_starts_a_new_battle_with_its_own_moments()
    {
        if (!_populated) return;

        var ended = await EndedBattleAsync();
        await _server.Get<DeadValleyWaveRegistry>().TickAsync(UnixTime.Now);

        await DeadValleyEntry.EnterAsync(_server, _second, _zone, 3);

        var fresh = Battles.Battles.Single(battle => battle.ZoneUid == _zone.Uid);
        Assert.NotSame(ended, fresh);
        Assert.NotNull(fresh.Find(_second.CharacterId));
        Assert.True(fresh.Remaining(UnixTime.Now) > SmallBossWave);

        await _server.Get<DeadValleyWaveRegistry>().TickAsync(fresh.EndsAt - SmallBossWave);

        var icons = _second.Received<GAME_CLIENT_MINIMAP_OBJECT_ADD>(PacketType.GameClientMinimapObjectAdd);
        Assert.NotEmpty(icons);
    }

    [GameDataFact]
    public async Task A_late_entrant_fights_until_the_running_battle_ends()
    {
        if (!_populated) return;

        await DeadValleyEntry.EnterAsync(_server, _first, _zone, 1);
        var battle = BattleOf(_first.CharacterId);
        battle.EndsAt = UnixTime.Now + 300;

        await DeadValleyEntry.EnterAsync(_server, _second, _zone, 3);

        Assert.Same(battle, BattleOf(_second.CharacterId));
        await _second.RunAsync<DungeonService>(async (dungeons, _) =>
            Assert.Equal(battle.EndsAt, (await dungeons.StayAsync(_second.CharacterId, DungeonService.DeadValley))!.Time));
    }

    [GameDataFact]
    public async Task A_fighter_away_when_its_battle_ended_is_finished_and_frees_the_battle()
    {
        if (!_populated) return;

        await EndedBattleAsync();

        await _server.Get<DeadValleyBattleEndRegistry>().SweepAsync(UnixTime.Now + DeadValleyBattleEndRegistry.GraceSeconds);

        Assert.Null(Battles.Fighter(_first.CharacterId));
        Assert.DoesNotContain(Battles.Battles, battle => battle.ZoneUid == _zone.Uid);

        await _first.RunAsync<DeadValleyService>(async (valley, _) =>
        {
            var log = Assert.Single(await valley.LogAsync(_first.CharacterId));
            Assert.Equal(750, log.Point);
        });
    }

    [GameDataFact]
    public async Task An_ended_battle_and_the_next_one_both_survive_a_restart()
    {
        if (!_populated) return;

        var ended = await EndedBattleAsync();
        await DeadValleyEntry.EnterAsync(_server, _second, _zone, 3);

        _restarted = await _server.SaveAndRestartAsync();

        var restored = _restarted.Get<DeadValleyBattleRegistry>();
        Assert.Equal(750, restored.Fighter(_first.CharacterId)!.Score);
        Assert.NotNull(restored.Fighter(_second.CharacterId));

        var current = restored.Battles.Single(battle => battle.ZoneUid == _zone.Uid);
        Assert.NotNull(current.Find(_second.CharacterId));
        Assert.Null(current.Find(_first.CharacterId));
        Assert.True(current.EndsAt > ended.EndsAt);
    }
}
