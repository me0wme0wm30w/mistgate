using Microsoft.Extensions.Logging.Abstractions;
using Mistgate.Config;
using Mistgate.Game.Buffs;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Combat.Passives;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Net;
using Mistgate.Net.Crypto;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Combat;

/// <summary>
/// PlayerDamageRegistry with triggered passives: crit damage, bash (skill SmiteBuffID, "target carries buff" passives, the
/// all-skills-bash state), skill-only passives of the attack and kill passives.
/// </summary>
public sealed class TriggeredPassiveResolveTests
{
    private static readonly DateTime Now = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>Hit roll 0.5 (hits), crit roll 0.0 (crits), spread 0.5.</summary>
    private static FixedRandom CritRolls() => new(0.5, 0.0, 0.5);

    /// <summary>Hit roll 0.5 (hits), crit roll 0.99 (no crit), spread 0.5.</summary>
    private static FixedRandom PlainRolls() => new(0.5, 0.99, 0.5);

    private readonly CombatConstantsRegistry _constants = new(TestServer.Data, new ServerConfig());

    private PlayerDamageRegistry Registry()
    {
        var tables = new StatTableRegistry(TestServer.Data);

        return new PlayerDamageRegistry(_constants, new PassiveTriggerRegistry(), new SkillPassiveRegistry(tables), tables);
    }

    private static ConditionalPassive Passive(int id, PassiveCondition condition, int value1 = 0, params (int, long)[] abilities)
    {
        return new ConditionalPassive(id, 1, 1, (int)condition, value1, 0, 100, 0, 0, abilities);
    }

    private static PlayerStrike Strike(
        IReadOnlyList<ConditionalPassive> passives,
        int skillId = 0,
        IReadOnlyList<SkillAttackEffect>? effects = null)
    {
        var stats = new CharacterStats(1, 50, new Dictionary<int, long> { [StatusId.PhysicalAttack] = 1000 }, 0)
        {
            ConditionalPassives = passives,
        };
        var session = new Session(new MemoryStream(), "Test", "test", new PacketCipherKey(new byte[16]), NullLogger.Instance);
        var attacker = new PlayerEntity { Session = session, CharacterId = 1, ZoneUid = 0, Name = "Attacker" };

        return new PlayerStrike(
            attacker,
            skillId,
            SkillStep: 0,
            stats,
            FallbackAttack: 10,
            new SkillDamage(1.0, 0, 0, 0, false),
            effects ?? [],
            SkillLevel: 1,
            BuffCaster.System,
            Blind: false);
    }

    private static MonsterEntity Monster() => TestMonsters.Entity(TestMonsters.Template(maxHp: 1_000_000));

    [GameDataFact]
    public void A_crit_damage_passive_doubles_the_crit_hit()
    {
        var doubleCrit = Passive(204033, PassiveCondition.OnCritAttack, 0, (59, 10000));

        var baseline = Registry().Resolve(Strike([]), Monster(), null, Now, CritRolls());
        var boosted = Registry().Resolve(Strike([doubleCrit]), Monster(), null, Now, CritRolls());

        Assert.True(boosted.Roll.Critical);
        Assert.Single(boosted.Procs);
        Assert.InRange(boosted.Roll.Damage, baseline.Roll.Damage * 2 - 1, baseline.Roll.Damage * 2 + 1);
    }

    [GameDataFact]
    public void A_crit_passive_does_not_fire_on_a_plain_hit()
    {
        var doubleCrit = Passive(204033, PassiveCondition.OnCritAttack, 0, (59, 10000));

        var hit = Registry().Resolve(Strike([doubleCrit]), Monster(), null, Now, PlainRolls());

        Assert.False(hit.Roll.Critical);
        Assert.Empty(hit.Procs);
    }

    [GameDataFact]
    public void A_target_buff_passive_turns_the_hit_into_a_bash_with_its_bash_damage()
    {
        var whenDazed = Passive(611111, PassiveCondition.OnAttackTargetBuff, 10010, (57, 1500));
        var onBash = Passive(706005, PassiveCondition.OnBashAttack);

        var baseline = Registry().Resolve(Strike([]), Monster(), null, Now, PlainRolls());
        var bashed = Registry().Resolve(Strike([whenDazed, onBash]), Monster(), null, Now, PlainRolls(), [10010]);
        var notDazed = Registry().Resolve(Strike([whenDazed, onBash]), Monster(), null, Now, PlainRolls(), [20020]);

        var expected = baseline.Roll.Damage * DamageFormula.BashMultiplier(_constants.Current, 1500);
        Assert.True(bashed.Bash);
        Assert.Equal(2, bashed.Procs.Count);
        Assert.InRange(bashed.Roll.Damage, expected - 1, expected + 1);
        Assert.False(notDazed.Bash);
        Assert.Empty(notDazed.Procs);
    }

    [GameDataFact]
    public void A_skill_hit_on_a_target_carrying_its_smite_buff_is_a_bash()
    {
        // Splitting Slash (1104) bashes a Dazed (10010) target.
        var onBash = Passive(706005, PassiveCondition.OnBashAttack);

        var bashed = Registry().Resolve(Strike([onBash], skillId: 1104), Monster(), null, Now, PlainRolls(), [10010]);
        var plain = Registry().Resolve(Strike([onBash], skillId: 1104), Monster(), null, Now, PlainRolls(), []);

        Assert.True(bashed.Bash);
        Assert.Contains(bashed.Procs, passive => passive.PassiveId == 706005);
        Assert.False(plain.Bash);
        Assert.DoesNotContain(plain.Procs, passive => passive.PassiveId == 706005);
    }

    [GameDataFact]
    public void The_all_skills_bash_state_makes_every_hit_a_bash()
    {
        var strike = Strike([]) with { AllSkillsBash = true };

        var hit = Registry().Resolve(strike, Monster(), null, Now, PlainRolls());

        Assert.True(hit.Bash);
    }

    [GameDataFact]
    public void Skill_only_passives_take_part_in_their_trigger_attack_only()
    {
        // SKILL_SPECIAL_ABILITY: skill 1102 levels 1..4, attack 110202 -> on-attack passive 600101.
        var triggerAttack = new SkillAttackEffect(110202, 1102, [], 0, 0, 0);
        var otherAttack = new SkillAttackEffect(110201, 1102, [], 0, 0, 0);

        var onTrigger = Registry().Resolve(Strike([], 1102, [triggerAttack]), Monster(), null, Now, PlainRolls());
        var onOther = Registry().Resolve(Strike([], 1102, [otherAttack]), Monster(), null, Now, PlainRolls());

        Assert.Contains(onTrigger.Procs, passive => passive.PassiveId == 600101 && passive.BuffLink == 10010);
        Assert.DoesNotContain(onOther.Procs, passive => passive.PassiveId == 600101);
    }

    [GameDataFact]
    public void Kill_passives_fire_on_the_kill_only()
    {
        var onKill = Passive(800001, PassiveCondition.OnKill) with { CoolTimeSeconds = 30 };
        var registry = Registry();
        var strike = Strike([onKill]);

        var hit = registry.Resolve(strike, Monster(), null, Now, PlainRolls());

        Assert.Empty(hit.Procs);
        Assert.Single(registry.FireOnKill(strike, Now, PlainRolls()));
        Assert.Empty(registry.FireOnKill(strike, Now.AddSeconds(29), PlainRolls()));
    }
}
