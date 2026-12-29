using Mistgate.Game.Buffs;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Pvp;
using Mistgate.Game.DeadValley;
using Mistgate.Game.Duel;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.Skills;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Server.Tests.Combat;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.PlayerKill;

/// <summary>
/// The PK penalty on the most chaotic grade's damage, the wanted-target damage boost, PvP crowd control resistance, the
/// PK modes forced by duels, matches and stages, aggressor marks across warps, and the dragon rage gauge.
/// </summary>
public sealed class PvpRuleExtrasTests : IAsyncLifetime
{
    private TestServer _server = null!;
    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync(level: 50));
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private PlayerEntity Player(Zone zone, long characterId) => new()
    {
        Session = _client.Session,
        CharacterId = characterId,
        ZoneUid = zone.Uid,
        Name = $"P{characterId}",
        Level = 50,
        Hp = 1000,
        MaxHp = 1000,
    };

    private static CharacterStats Stats(params (int Id, long Value)[] values) =>
        new(1, 50, values.ToDictionary(value => value.Id, value => value.Value), 0);

    private static PlayerStrike Strike(PlayerEntity attacker) => new(
        attacker, 0, 1, null, 500, SkillDamage.None, [], 1, new BuffCaster(1, (ulong)attacker.CharacterId), false);

    [GameDataFact]
    public void The_most_chaotic_grade_deals_its_penalty_less_damage()
    {
        var registry = _server.Get<PlayerDamageRegistry>();
        var constants = _server.Get<CombatConstantsRegistry>().Current;
        var zone = new Zone(93_001, 300330);
        var attacker = Player(zone, 1);
        var roll = new DamageRoll(10_000, true, false);

        Assert.Equal(roll, registry.WithPkPenalty(Strike(attacker), roll, new FixedRandom(0.5)));

        attacker.PkGrade = constants.PkPenaltyGrade;
        var cut = registry.WithPkPenalty(Strike(attacker), roll, new FixedRandom(0.5));

        var expected = 10_000 * (100 - (constants.PkPenaltyDamageMin + constants.PkPenaltyDamageMax) / 2.0) / 100;
        Assert.Equal((long)expected, cut.Damage);
    }

    [GameDataFact]
    public void Wanted_targets_take_the_attackers_wanted_damage_boost()
    {
        var attacker = Stats((StatusId.PhysicalAttack, 10_000), (StatusId.AtkWantedDamage, 2000));

        long Roll(PvpTargetTraits traits) => PvpDamageFormula.PlayerVsPlayer(
            CombatConstants.Default,
            new FixedRandom(0.0, 0.99, 0.5),
            attacker,
            10,
            SkillDamage.None,
            Stats(),
            1_000_000,
            traits).Damage;

        Assert.True(Roll(new PvpTargetTraits(false, true)) > Roll(PvpTargetTraits.None));
    }

    [GameDataFact]
    public void Pvp_stun_and_knock_down_resistances_lower_the_crowd_control_chance()
    {
        var stun = new SkillAttackEffect(1, 1, [], 2, 1, 0);
        var knockDown = stun with { CrowdControlType = 6 };

        Assert.Equal(1.0, PvpResist.Chance(stun, null, null));
        Assert.Equal(0.6, PvpResist.Chance(stun, Stats(), Stats((StatusId.PvpStunResist, 400))), 3);
        Assert.Equal(1.0, PvpResist.Chance(knockDown, Stats(), Stats((StatusId.PvpStunResist, 400))));
        Assert.Equal(0.0, PvpResist.Chance(knockDown, Stats(), Stats((StatusId.PvpKnockDownResist, 2000))));
        Assert.False(PvpResist.CrowdControlLands(knockDown, null, Stats((StatusId.PvpKnockDownResist, 2000)), Random.Shared));
    }

    [GameDataFact]
    public async Task Duels_matches_and_stages_without_pvp_force_their_pk_mode()
    {
        var field = new Zone(93_002, 300330);
        var first = Player(field, 11);
        var second = Player(field, 12);

        await _client.RunAsync<PvpRulesService>((rules, _) =>
        {
            Assert.Null(rules.ForcedMode(field, first));

            _server.Get<DuelRegistry>().Start(first.CharacterId, second.CharacterId, DateTime.UtcNow.AddMinutes(3));
            Assert.Equal(PkModes.Duel, rules.ForcedMode(field, first));

            Assert.Equal(PkModes.Locked, rules.ForcedMode(new Zone(93_003, 1001), Player(field, 13)));

            return Task.CompletedTask;
        });

        var valley = _server.Get<DeadValleyRulesRegistry>();
        if (valley.Info is null) return;

        var valleyZone = new Zone(93_004, valley.StageId);
        var fighter = Player(valleyZone, 14);
        await _server.Get<DeadValleyBattleRegistry>().JoinAsync(valleyZone, fighter);
        Assert.Equal(PkModes.Match, _server.Get<PvpArenaRegistry>().ForcedMode(valleyZone, fighter.CharacterId));
    }

    [GameDataFact]
    public async Task An_aggressor_mark_is_shown_again_after_a_warp()
    {
        var zone = new Zone(93_005, 300330);
        var before = Player(zone, _client.CharacterId);
        _server.Get<PkAggressorRegistry>().Mark(before.CharacterId, 99, DateTime.UtcNow);

        var after = Player(zone, _client.CharacterId);
        await _client.RunAsync<PkStateService>((states, _) => states.PrepareAsync(after));

        Assert.Equal(1, after.ToAppear().PkAssault);
        Assert.Equal(0, before.ToAppear().PkAssault);
    }

    [GameDataFact]
    public void The_dragon_rage_gauge_fills_to_its_maximum_and_pays_the_ultimate()
    {
        var vitals = _server.Get<VitalsRegenRegistry>();
        var ultimate = TestServer.Data.Table("SKILL").Find("SkillId", 1403)!;
        var cost = SkillCastService.RageCost(ultimate);
        var maxRage = TestServer.Data.Table("CLASS").Find("ClassId", 1)!.Int("MaxRage");

        vitals.Update(777, Stats((StatusId.MaxHp, 100)), 0, 0, cost - 1);

        Assert.True(cost > 0);
        Assert.False(vitals.TrySpendRage(777, cost));
        Assert.Equal(maxRage, vitals.AddRage(777, maxRage * 2));
        Assert.True(vitals.TrySpendRage(777, cost));
        Assert.Equal(maxRage - cost, vitals.Find(777)!.Rage);
    }
}
