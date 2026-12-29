using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.DeadValley;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.DeadValley;

/// <summary>
/// The Great Lightning Circle on the real tables: its phases, helpers and areas, the helper's warning before the circles
/// strike, the flat damage of every link inside an area, a death to the lightning that credits no player, and the
/// areas of phases already past standing at once when a battle is first seen late.
/// </summary>
public sealed class DeadValleyLightningTests : IAsyncLifetime
{
    private const int FirstPhase = 480, SecondPhase = 240;
    private const int FirstHelper = 1440007, SecondHelper = 1440008, HelperBuff = 1540;
    private const int LargeCircle = 1400001, SmallCircle = 1400002, Strip = 1400003, LightningBuff = 501201;
    private const int FlatDamage = 1000;

    private TestServer _server = null!;

    private TestClient _first = null!;

    private Zone _zone = null!;

    private bool _populated;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _first = _server.Connect(await _server.CreateCharacterAsync(classId: 1));

        var rules = _server.Get<DeadValleyRulesRegistry>();
        _populated = rules.Info is not null && Lightning.Phases.Count > 0;
        _zone = DeadValleyEntry.SharedZone(_server, _first.CharacterId);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private DeadValleyLightningRulesRegistry Lightning => _server.Get<DeadValleyLightningRulesRegistry>();

    private DeadValleyWaveRegistry Waves => _server.Get<DeadValleyWaveRegistry>();

    private DeadValleyBattle Battle => _server.Get<DeadValleyBattleRegistry>().Battles.Single(battle => battle.ZoneUid == _zone.Uid);

    private List<int> Living(params int[] monsterIds) =>
        _zone.Monsters.Values
            .Where(monster => !monster.Dead && monsterIds.Contains(monster.MonsterId))
            .Select(monster => monster.MonsterId)
            .ToList();

    /// <summary>The damage of every lightning hit on the player seen so far (zone-wide STRUCK from a monster).</summary>
    private List<long> LightningHits(PlayerEntity player) =>
        _first.Received<_packet_s_struck>(PacketType.GameClientStruck)
            .Where(hit => hit.Uid == (ulong)player.CharacterId && hit.AttackerType == EntityTypes.Monster)
            .Select(hit => hit.Damage)
            .ToList();

    private static bool Struck(IEnumerable<DeadValleyLightningStriker> strikers, float x, float y) =>
        strikers.Any(striker => striker.Covers(new _vector3 { X = x, Y = y }));

    /// <summary>A fighter of the battle standing in the valley at <paramref name="x"/>, <paramref name="y"/>.</summary>
    private async Task<PlayerEntity> FighterAtAsync(TestClient client, float x, float y, int? hp = null)
    {
        var player = await DeadValleyEntry.EnterAsync(_server, client, _zone, 1);
        player.Position = new _vector3 { X = x, Y = y };
        await _server.Get<WorldService>().EnterAsync(player, _zone);

        player.Hp = hp ?? player.MaxHp;

        return player;
    }

    [GameDataFact]
    public void The_phases_come_with_their_helpers_and_areas_from_the_tables()
    {
        if (!_populated) return;

        var phases = Lightning.Phases;
        Assert.Equal([FirstPhase, SecondPhase], phases.Select(phase => phase.RemainingSeconds));
        Assert.Equal([FirstHelper, SecondHelper], phases.Select(phase => phase.HelperMonsterId));
        Assert.All(phases, phase => Assert.Equal(HelperBuff, phase.HelperBuffId));
        Assert.All(phases, phase => Assert.Equal(2, phase.WarningSeconds));

        Assert.Equal(5, phases[0].Strikers.Count(striker => striker.MonsterId == SmallCircle));
        Assert.Equal(10, phases[0].Strikers.Count(striker => striker.MonsterId == Strip));
        Assert.Equal(5, phases[1].Strikers.Count(striker => striker.MonsterId == LargeCircle));
        Assert.Equal(5, phases[1].Strikers.Count(striker => striker.MonsterId == Strip));

        var large = phases[1].Strikers.First(striker => striker.MonsterId == LargeCircle).Attack;
        Assert.Equal(DeadValleyLightningShape.Circle, large.Shape);
        Assert.Equal(4900, large.Reach);
        Assert.Equal(10, large.Chain.Length);
        Assert.Equal(100147900, large.Chain[0]);
        Assert.Equal([LightningBuff], large.Buffs);

        var strip = phases[1].Strikers.First(striker => striker.MonsterId == Strip).Attack;
        Assert.Equal(DeadValleyLightningShape.Strip, strip.Shape);
        Assert.Equal((6850f, 2450f), (strip.Reach, strip.Width));
    }

    [GameDataFact]
    public void The_areas_cover_the_side_platforms_first_then_the_outer_rooms_never_the_centre()
    {
        if (!_populated) return;

        var (first, second) = (Lightning.Phases[0].Strikers, Lightning.Phases[1].Strikers);

        // the side platform between the two upper rooms
        Assert.True(Struck(first, 0, -19_500));
        Assert.False(Struck(second, 0, -19_500));

        // an outer boss room and the bridge from it toward the centre
        Assert.True(Struck(second, 30, 21_184));
        Assert.True(Struck(second, 0, 11_000));
        Assert.False(Struck(first, 30, 21_184));
        Assert.False(Struck(first, 0, 11_000));

        // the centre and an inner boss room stay safe
        Assert.False(Struck(first.Concat(second), 0, 0));
        Assert.False(Struck(first.Concat(second), 5_545, 1_900));
    }

    [GameDataFact]
    public async Task A_phase_is_announced_by_its_helper_then_its_circles_strike_every_second()
    {
        if (!_populated) return;

        var spot = Lightning.Phases[0].Strikers.First(striker => striker.MonsterId == SmallCircle);
        var inside = await FighterAtAsync(_first, spot.X, spot.Y);
        var second = _server.Connect(await _server.CreateCharacterAsync(classId: 2));
        var safe = await FighterAtAsync(second, 0, 0);

        await Waves.TickAsync(Battle.EndsAt - 700);
        await Waves.TickAsync(Battle.EndsAt - FirstPhase);

        Assert.Equal([FirstHelper], Living(FirstHelper));
        Assert.Empty(Living(LargeCircle, SmallCircle, Strip));

        await Waves.TickAsync(Battle.EndsAt - FirstPhase + 1);
        var helper = _zone.Monsters.Values.Single(monster => monster.MonsterId == FirstHelper);
        Assert.Equal(helper.MaxHp - 10_000, helper.Hp);
        Assert.Empty(Living(LargeCircle, SmallCircle, Strip));

        _first.ClearSent();
        await Waves.TickAsync(Battle.EndsAt - FirstPhase + 2);

        Assert.True(helper.Dead);
        Assert.Equal(15, Living(SmallCircle, Strip).Count);
        Assert.Equal([FlatDamage], LightningHits(inside));
        Assert.Empty(LightningHits(safe));
        var casts = _first.Received<_packet_s_attackNpc>(PacketType.GameClientAttackNpc);
        Assert.Contains(casts, cast => cast.AttackId == 100147910 && !cast.IsLinkAttack);

        _first.ClearSent();
        await Waves.TickAsync(Battle.EndsAt - FirstPhase + 3);

        Assert.Equal([FlatDamage], LightningHits(inside));
        casts = _first.Received<_packet_s_attackNpc>(PacketType.GameClientAttackNpc);
        Assert.Contains(casts, cast => cast.AttackId == 100147911 && cast.IsLinkAttack);
    }

    [GameDataFact]
    public async Task A_fighter_killed_by_the_lightning_dies_to_a_monster_and_nobody_scores()
    {
        if (!_populated) return;

        var spot = Lightning.Phases[0].Strikers.First(striker => striker.MonsterId == SmallCircle);
        var victim = await FighterAtAsync(_first, spot.X, spot.Y, FlatDamage + 500);
        var battles = _server.Get<DeadValleyBattleRegistry>();

        await Waves.TickAsync(Battle.EndsAt - 300);
        await Waves.TickAsync(Battle.EndsAt - 299);

        Assert.Equal(0, victim.Hp);
        var die = Assert.Single(_first.Received<_packet_game_client_die>(PacketType.GameClientDie));
        Assert.Equal(EntityTypes.Monster, die.AttackerType);
        Assert.Contains(die.AttackerTid, new[] { SmallCircle, Strip });

        var fighter = battles.Fighter(victim.CharacterId)!;
        Assert.Equal(1, fighter.Deaths);
        Assert.All(Battle.Fighters, other => Assert.Equal(0, other.Kills));
        Assert.Equal(0, fighter.Score);
    }

    [GameDataFact]
    public async Task Phases_already_past_when_a_battle_is_first_seen_strike_at_once()
    {
        if (!_populated) return;

        await DeadValleyEntry.EnterAsync(_server, _first, _zone, 1);

        await Waves.TickAsync(Battle.EndsAt - 300);

        Assert.Equal(15, Living(SmallCircle, Strip).Count);
        Assert.Empty(Living(FirstHelper, SecondHelper));

        await Waves.TickAsync(Battle.EndsAt - SecondPhase);
        Assert.Equal([SecondHelper], Living(SecondHelper));

        await Waves.TickAsync(Battle.EndsAt - SecondPhase + 1);
        await Waves.TickAsync(Battle.EndsAt - SecondPhase + 2);

        Assert.Equal(25, Living(LargeCircle, SmallCircle, Strip).Count);
        Assert.Equal(25, _server.Get<DeadValleyLightningRegistry>().Strikers(_zone.Uid).Count);
    }

    [GameDataFact]
    public async Task The_circles_take_no_damage_and_nothing_of_the_lightning_ever_respawns()
    {
        if (!_populated) return;

        var spot = Lightning.Phases[0].Strikers.First(striker => striker.MonsterId == SmallCircle);
        var inside = await FighterAtAsync(_first, spot.X, spot.Y);

        await Waves.TickAsync(Battle.EndsAt - FirstPhase);
        await Waves.TickAsync(Battle.EndsAt - FirstPhase + 1);
        await Waves.TickAsync(Battle.EndsAt - FirstPhase + 2);

        var circle = _zone.Monsters.Values.First(monster => monster.MonsterId == SmallCircle);
        var hit = _server.Get<MonsterAiRegistry>().Damage(circle, inside.CharacterId, circle.MaxHp * 2L, false);

        Assert.Equal(0, hit.Damage);
        Assert.Equal(circle.MaxHp, hit.Hp);
        Assert.Equal(circle.MaxHp, circle.Hp);

        var helper = _zone.Monsters.Values.Single(monster => monster.MonsterId == FirstHelper);
        var longAfter = helper.DiedAt.AddDays(1);
        Assert.False(MonsterSpawnRegistry.StepDead(_zone, helper, longAfter, []));
        Assert.Empty(Living(FirstHelper));
    }

    [GameDataFact]
    public async Task The_lightning_leaves_the_valley_when_the_battle_time_is_over()
    {
        if (!_populated) return;

        await DeadValleyEntry.EnterAsync(_server, _first, _zone, 1);
        await Waves.TickAsync(Battle.EndsAt - 200);
        Assert.Equal(25, Living(LargeCircle, SmallCircle, Strip).Count);

        await Waves.TickAsync(Battle.EndsAt);

        Assert.Empty(_zone.Monsters.Values.Where(monster => monster.MonsterId is LargeCircle or SmallCircle or Strip));
        Assert.Empty(_server.Get<DeadValleyLightningRegistry>().Strikers(_zone.Uid));
    }

    [GameDataFact]
    public async Task The_lightning_leaves_the_valley_when_the_battle_is_dropped()
    {
        if (!_populated) return;

        await DeadValleyEntry.EnterAsync(_server, _first, _zone, 1);
        var endsAt = Battle.EndsAt;
        await Waves.TickAsync(endsAt - FirstPhase);
        Assert.Single(Living(FirstHelper));

        _server.Get<DeadValleyBattleRegistry>().Finish(_first.CharacterId);
        await Waves.TickAsync(endsAt - FirstPhase + 1);

        Assert.Empty(_zone.Monsters.Values.Where(monster => monster.MonsterId is FirstHelper));
    }

    [GameDataFact]
    public async Task A_battle_first_seen_after_its_time_is_over_gets_no_lightning()
    {
        if (!_populated) return;

        await DeadValleyEntry.EnterAsync(_server, _first, _zone, 1);
        await Waves.TickAsync(Battle.EndsAt + 5);

        Assert.Empty(Living(LargeCircle, SmallCircle, Strip, FirstHelper, SecondHelper));
    }

    [GameDataFact]
    public async Task A_new_battle_right_after_the_last_one_starts_its_own_schedule()
    {
        if (!_populated) return;

        await DeadValleyEntry.EnterAsync(_server, _first, _zone, 1);
        await Waves.TickAsync(Battle.EndsAt - 200);
        _server.Get<DeadValleyBattleRegistry>().Finish(_first.CharacterId);

        var next = _server.Connect(await _server.CreateCharacterAsync(classId: 2));
        await DeadValleyEntry.EnterAsync(_server, next, _zone, 2);
        await Waves.TickAsync(Battle.EndsAt - 700);

        Assert.Empty(Living(LargeCircle, SmallCircle, Strip));

        await Waves.TickAsync(Battle.EndsAt - 660);
        Assert.Equal(5, _zone.Monsters.Values.Count(monster => monster.MonsterId / 10 == 141000 && !monster.Dead));

        await Waves.TickAsync(Battle.EndsAt - FirstPhase);
        Assert.Equal([FirstHelper], Living(FirstHelper));
    }

    [GameDataFact]
    public async Task The_lightning_only_strikes_fighters_of_the_battle()
    {
        if (!_populated) return;

        var spot = Lightning.Phases[0].Strikers.First(striker => striker.MonsterId == SmallCircle);
        var fighter = await FighterAtAsync(_first, spot.X, spot.Y);

        var outsider = _server.Connect(await _server.CreateCharacterAsync(classId: 2));
        var bystander = new PlayerEntity
        {
            Session = outsider.Session,
            CharacterId = outsider.CharacterId,
            ZoneUid = _zone.Uid,
            Name = "Bystander",
            Position = new _vector3 { X = spot.X, Y = spot.Y },
        };
        await _server.Get<WorldService>().EnterAsync(bystander, _zone);
        bystander.Hp = bystander.MaxHp;

        await Waves.TickAsync(Battle.EndsAt - 300);

        Assert.Equal([FlatDamage], LightningHits(fighter));
        Assert.Empty(LightningHits(bystander));
    }
}
